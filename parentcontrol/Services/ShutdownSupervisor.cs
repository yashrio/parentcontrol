namespace parentcontrol.Services;

/// <summary>
/// 让“到点的关机”一直有效：发起关机后只要本进程还在运行，就说明电脑没有关掉，
/// 于是在重试间隔后立即再次发起，直到电脑真正关机或关机要求被取消。
/// </summary>
public sealed class ShutdownSupervisor : IDisposable
{
    private const int FailureLogInterval = 15;

    private readonly Func<ShutdownAttemptResult> _attempt;
    private readonly TimeSpan _retryInterval;
    private readonly Action<string> _log;
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, ShutdownDemand> _demands = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _signal = new(0);
    private Thread? _worker;
    private int _attemptCount;
    private int _consecutiveFailures;
    private int _lastFailureCode;
    private bool _acceptanceLogged;
    private bool _disposed;

    private sealed class ShutdownDemand(string key, string reason, Func<bool>? isStillDue)
    {
        public string Key { get; } = key;
        public string Reason { get; } = reason;
        public Func<bool>? IsStillDue { get; set; } = isStillDue;
    }

    /// <summary>
    /// 每次发起关机尝试后触发，用于诊断和测试。
    /// </summary>
    public event EventHandler<ShutdownAttemptEventArgs>? Attempted;

    public int AttemptCount => Volatile.Read(ref _attemptCount);

    public int ActiveDemandCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _demands.Count;
            }
        }
    }

    public ShutdownSupervisor(
        Func<ShutdownAttemptResult> attempt,
        TimeSpan retryInterval,
        Action<string> log)
    {
        _attempt = attempt ?? throw new ArgumentNullException(nameof(attempt));
        if (retryInterval < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(retryInterval));
        }

        _retryInterval = retryInterval;
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    /// <summary>
    /// 登记一条关机要求并立即发起关机。<paramref name="isStillDue"/> 在每次尝试前重新检查，
    /// 返回 false 时这条要求作废（例如家长提高了时长限制或取消了定时关机）。
    /// </summary>
    public void Demand(string key, string reason, Func<bool>? isStillDue = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        bool added;
        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            if (_demands.TryGetValue(key, out var existing))
            {
                existing.IsStillDue ??= isStillDue;
                added = false;
            }
            else
            {
                _demands[key] = new ShutdownDemand(key, reason, isStillDue);
                added = true;
            }

            _worker ??= StartWorker();
        }

        if (added)
        {
            _log($"需要关机：{reason}");
        }

        _signal.Release();
    }

    /// <summary>
    /// 取消一条关机要求。之后不再发起关机尝试。
    /// </summary>
    public void Release(string key)
    {
        bool removed;
        lock (_syncRoot)
        {
            removed = !_disposed && _demands.Remove(key);
        }

        if (removed)
        {
            _log($"已取消关机要求：{key}");
            _signal.Release();
        }
    }

    public bool HasDemand(string key)
    {
        lock (_syncRoot)
        {
            return _demands.ContainsKey(key);
        }
    }

    private Thread StartWorker()
    {
        var worker = new Thread(RunLoop)
        {
            Name = "ParentControl.ShutdownSupervisor",
            IsBackground = true
        };
        worker.Start();
        return worker;
    }

    private void RunLoop()
    {
        while (!_disposed)
        {
            try
            {
                _signal.Wait();
                DrainSignal();
                // 从空闲被唤醒：开始新一轮监督，日志统计重新计数。
                _consecutiveFailures = 0;
                _acceptanceLogged = false;
                EnforceActiveDemands();
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (Exception ex)
            {
                // 监督循环不能停：没有别的地方会重新启动它。
                _log($"关机监督循环异常：{ex.Message}");
                try
                {
                    _signal.Wait(_retryInterval);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }
        }
    }

    private void EnforceActiveDemands()
    {
        while (!_disposed)
        {
            var reasons = PruneAndGetReasons();
            if (reasons.Count == 0)
            {
                return;
            }

            Attempt();
            var wokeEarly = _signal.Wait(_retryInterval);
            if (wokeEarly)
            {
                DrainSignal();
            }
        }
    }

    /// <summary>
    /// 重新检查每条关机要求是否仍然成立，丢弃已经不成立的要求。
    /// </summary>
    private List<string> PruneAndGetReasons()
    {
        List<ShutdownDemand> snapshot;
        lock (_syncRoot)
        {
            snapshot = _demands.Values.ToList();
        }

        var reasons = new List<string>();
        foreach (var demand in snapshot)
        {
            if (IsStillDue(demand))
            {
                reasons.Add(demand.Reason);
                continue;
            }

            lock (_syncRoot)
            {
                if (_demands.TryGetValue(demand.Key, out var current) && ReferenceEquals(current, demand))
                {
                    _demands.Remove(demand.Key);
                }
            }

            _log($"关机要求已不再成立：{demand.Reason}");
        }

        return reasons;
    }

    private bool IsStillDue(ShutdownDemand demand)
    {
        if (demand.IsStillDue is null)
        {
            return true;
        }

        try
        {
            return demand.IsStillDue();
        }
        catch (Exception ex)
        {
            // 读不到当前配置时不能放弃关机，下一次尝试前会再检查。
            _log($"无法重新检查关机条件，继续关机：{ex.Message}");
            return true;
        }
    }

    private ShutdownAttemptResult Attempt()
    {
        ShutdownAttemptResult result;
        try
        {
            result = _attempt() ?? ShutdownAttemptResult.Failed("none", 0, "没有返回结果");
        }
        catch (Exception ex)
        {
            result = ShutdownAttemptResult.Failed("exception", 0, ex.Message);
        }

        Interlocked.Increment(ref _attemptCount);
        try
        {
            Attempted?.Invoke(this, new ShutdownAttemptEventArgs(result));
        }
        catch (Exception ex)
        {
            _log($"关机尝试事件处理异常：{ex.Message}");
        }

        LogAttempt(result);
        return result;
    }

    private void LogAttempt(ShutdownAttemptResult result)
    {
        if (result.Accepted)
        {
            _consecutiveFailures = 0;
            // 正常关机只需几秒，受理之后每次重复请求不再逐条记录。
            if (!_acceptanceLogged)
            {
                _acceptanceLogged = true;
                _log($"已发起关机请求（{result.Method}），电脑未关机将每{_retryInterval.TotalSeconds:0.#}秒重试");
            }

            return;
        }

        _consecutiveFailures++;
        _acceptanceLogged = false;
        var codeChanged = result.ErrorCode != _lastFailureCode;
        _lastFailureCode = result.ErrorCode;
        if (_consecutiveFailures == 1 || codeChanged || _consecutiveFailures % FailureLogInterval == 0)
        {
            _log($"关机失败（连续第{_consecutiveFailures}次），将立即重试。{result.Detail}");
        }
    }

    private void DrainSignal()
    {
        while (_signal.Wait(0))
        {
        }
    }

    public void Dispose()
    {
        Thread? worker;
        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _demands.Clear();
            worker = _worker;
        }

        if (worker != null)
        {
            try
            {
                _signal.Release();
            }
            catch (ObjectDisposedException)
            {
            }

            worker.Join(TimeSpan.FromSeconds(2));
        }

        _signal.Dispose();
    }
}
