namespace parentcontrol.Services;

public enum ScreenCaptureStatus
{
    Captured,
    NotAuthorized,
    TooFrequent
}

public sealed record ScreenCaptureOutcome(ScreenCaptureStatus Status, ScreenImage? Image);

/// <summary>
/// 管理“哪个请求方已被允许查看屏幕”，并限制截图频率。
/// 授权由调用方在校验管理员密码后发放；一段时间没有新的截图请求后自动失效。
/// </summary>
public sealed class ScreenViewService
{
    /// <summary>
    /// 网页被直接关掉时不会发停止指令，这么久没有新请求就视为已停止查看。
    /// </summary>
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(2);

    /// <summary>
    /// 同一请求方两次截图之间的最小间隔。
    /// </summary>
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(1);

    private sealed class Authorization
    {
        public DateTime LastActivityUtc { get; set; }
        public DateTime LastCaptureUtc { get; set; } = DateTime.MinValue;
    }

    private readonly Func<ScreenImage> _capture;
    private readonly Func<DateTime> _nowUtc;
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, Authorization> _authorizations = new(StringComparer.OrdinalIgnoreCase);

    public ScreenViewService(Func<ScreenImage> capture, Func<DateTime>? nowUtc = null)
    {
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _nowUtc = nowUtc ?? (() => DateTime.UtcNow);
    }

    /// <summary>
    /// 允许某个请求方查看屏幕。请求方为空时返回 false。
    /// </summary>
    public bool Authorize(string? requesterDeviceId)
    {
        if (string.IsNullOrWhiteSpace(requesterDeviceId))
        {
            return false;
        }

        lock (_syncRoot)
        {
            var now = _nowUtc();
            if (_authorizations.TryGetValue(requesterDeviceId, out var existing))
            {
                existing.LastActivityUtc = now;
            }
            else
            {
                _authorizations[requesterDeviceId] = new Authorization { LastActivityUtc = now };
            }
        }

        return true;
    }

    public void Revoke(string? requesterDeviceId)
    {
        if (string.IsNullOrWhiteSpace(requesterDeviceId))
        {
            return;
        }

        lock (_syncRoot)
        {
            _authorizations.Remove(requesterDeviceId);
        }
    }

    public bool IsAuthorized(string? requesterDeviceId)
    {
        if (string.IsNullOrWhiteSpace(requesterDeviceId))
        {
            return false;
        }

        lock (_syncRoot)
        {
            return _authorizations.TryGetValue(requesterDeviceId, out var authorization)
                   && _nowUtc() - authorization.LastActivityUtc <= IdleTimeout;
        }
    }

    /// <summary>
    /// 尝试为请求方截一张图。未授权或间隔太短时不截图。
    /// </summary>
    public ScreenCaptureOutcome TryCapture(string? requesterDeviceId)
    {
        if (string.IsNullOrWhiteSpace(requesterDeviceId))
        {
            return new ScreenCaptureOutcome(ScreenCaptureStatus.NotAuthorized, null);
        }

        lock (_syncRoot)
        {
            var now = _nowUtc();
            if (!_authorizations.TryGetValue(requesterDeviceId, out var authorization)
                || now - authorization.LastActivityUtc > IdleTimeout)
            {
                return new ScreenCaptureOutcome(ScreenCaptureStatus.NotAuthorized, null);
            }

            authorization.LastActivityUtc = now;
            if (now - authorization.LastCaptureUtc < MinInterval)
            {
                return new ScreenCaptureOutcome(ScreenCaptureStatus.TooFrequent, null);
            }

            authorization.LastCaptureUtc = now;
        }

        return new ScreenCaptureOutcome(ScreenCaptureStatus.Captured, _capture());
    }
}
