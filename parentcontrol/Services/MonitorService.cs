using System.Diagnostics;
using System.Runtime.InteropServices;
using parentcontrol.Models;

namespace parentcontrol.Services;

/// <summary>
/// 监控服务 - 负责时长监控和程序阻止
/// </summary>
public class MonitorService : IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly AppTrackerService? _appTrackerService;
    private readonly System.Windows.Forms.Timer _monitorTimer;
    private readonly SessionNotificationWindow _sessionWindow;
    private bool _isRunning;
    private bool _isLocked;
    private bool _isSessionLocked;  // Windows 会话是否被锁定（用户手动锁屏）
    private bool _warningShown;
    private bool _timeSlotWarningShown;  // 时间段警告是否已显示
    private bool _isActionExecuted;
    private DateTime _lastCheckTime;
    private readonly ScheduledShutdownStateService _scheduledShutdownStateService;
    /// <summary>
    /// 当超时时触发
    /// </summary>
    public event EventHandler<TimeLimitEventArgs>? TimeLimitReached;

    /// <summary>
    /// 当不在允许时间段时触发
    /// </summary>
    public event EventHandler<TimeSlotEventArgs>? OutsideAllowedTime;

    /// <summary>
    /// 当阻止程序时触发
    /// </summary>
    public event EventHandler<BlockedAppEventArgs>? AppBlocked;

    /// <summary>
    /// 当使用时间更新时触发
    /// </summary>
    public event EventHandler<UsageUpdateEventArgs>? UsageUpdated;

    /// <summary>
    /// 当即将超时需要警告时触发
    /// </summary>
    public event EventHandler<TimeLimitWarningEventArgs>? TimeLimitWarning;

    /// <summary>
    /// 当即将超出允许时间段需要警告时触发
    /// </summary>
    public event EventHandler<TimeSlotWarningEventArgs>? TimeSlotWarning;

    /// <summary>
    /// 当锁定解除时触发（如用户增加时长限制后）
    /// </summary>
    public event EventHandler? LockReleased;

    /// <summary>
    /// 当定时关机进入宽限期或需要执行时触发
    /// </summary>
    public event EventHandler<ScheduledShutdownEventArgs>? ScheduledShutdownDue;

    /// <summary>
    /// 是否已锁定
    /// </summary>
    public bool IsLocked => _isLocked;

    /// <summary>
    /// Windows 会话是否处于锁屏状态
    /// </summary>
    public bool IsSessionLocked => _isSessionLocked;

    /// <summary>
    /// 是否已显示警告
    /// </summary>
    public bool WarningShown => _warningShown;

    public MonitorService(SettingsService settingsService, AppTrackerService? appTrackerService = null)
    {
        _settingsService = settingsService;
        _appTrackerService = appTrackerService;
        _scheduledShutdownStateService = new ScheduledShutdownStateService();
        _monitorTimer = new System.Windows.Forms.Timer();
        _monitorTimer.Tick += OnMonitorTick;
        _lastCheckTime = DateTime.UtcNow;
        _warningShown = false;
        _sessionWindow = new SessionNotificationWindow(OnSessionUnlock, OnSessionLock);

        // 订阅配置变更事件
        _settingsService.SettingsChanged += OnSettingsChanged;
    }

    /// <summary>
    /// 配置变更处理
    /// </summary>
    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        System.Diagnostics.Debug.WriteLine("MonitorService: Settings changed, updating...");
        UpdateMonitorInterval();
        RecheckStatus();
    }

    public void Start()
    {
        if (_isRunning)
        {
            return;
        }

        _isRunning = true;
        _warningShown = false;
        _timeSlotWarningShown = false;
        _isActionExecuted = false;
        _lastCheckTime = DateTime.UtcNow;
        _monitorTimer.Interval = _settingsService.Settings.MonitorIntervalSeconds * 1000;
        _monitorTimer.Start();

        // A machine booted after a scheduled time must be shut down again immediately.
        var startupSettings = _settingsService.GetEffectiveSettings();
        if (startupSettings.EnableScheduledShutdown)
        {
            CheckScheduledShutdown(startupSettings);
        }

        // 启动应用跟踪服务
        _appTrackerService?.Start();

        // 启动时先检查日期变化，重置使用记录
        var currentUsage = _settingsService.Usage;
        if (currentUsage.Date != DateOnly.FromDateTime(DateTime.Today))
        {
            _settingsService.LoadUsage();
            _isLocked = false;
            _warningShown = false;
            _timeSlotWarningShown = false;
            _isActionExecuted = false;
        }

        // 启动时检查是否已经超时
        if (_settingsService.IsOverTimeLimit())
        {
            _isLocked = true;
            _isActionExecuted = true;
            TimeLimitReached?.Invoke(this, new TimeLimitEventArgs
            {
                UsedMinutes = _settingsService.Usage.TotalSeconds / 60,
                MaxMinutes = _settingsService.Settings.MaxDailyMinutes
            });
        }
        // 启动时检查是否在允许时间段外
        else if (!_settingsService.IsWithinAllowedTime())
        {
            _isLocked = true;
            _isActionExecuted = true;
            OutsideAllowedTime?.Invoke(this, new TimeSlotEventArgs
            {
                Action = GetEffectiveAction()
            });
        }
        else
        {
            _isLocked = false;
        }

        if (_isLocked)
        {
            _appTrackerService?.PauseTracking();
        }
    }

    /// <summary>
    /// 停止监控
    /// </summary>
    public void Stop()
    {
        _isRunning = false;
        _monitorTimer.Stop();
        _appTrackerService?.PauseTracking();
    }

    /// <summary>
    /// 更新监控间隔（设置修改后调用）
    /// </summary>
    public void UpdateMonitorInterval()
    {
        if (_isRunning)
        {
            _monitorTimer.Interval = _settingsService.Settings.MonitorIntervalSeconds * 1000;
        }
    }

    /// <summary>
    /// 重新检查状态（设置修改后调用）
    /// </summary>
    public void RecheckStatus()
    {
        if (!_isRunning)
        {
            return;
        }

        // 先检查日期变化，重置使用记录
        var currentUsage = _settingsService.Usage;
        if (currentUsage.Date != DateOnly.FromDateTime(DateTime.Today))
        {
            _settingsService.LoadUsage();
            _isLocked = false;
            _warningShown = false;
            _timeSlotWarningShown = false;
            _isActionExecuted = false;
        }

        // 检查是否超时
        if (_settingsService.IsOverTimeLimit())
        {
            if (!_isLocked)
            {
                _isLocked = true;
                _isActionExecuted = true;
                TimeLimitReached?.Invoke(this, new TimeLimitEventArgs
                {
                    UsedMinutes = _settingsService.Usage.TotalSeconds / 60,
                    MaxMinutes = _settingsService.Settings.MaxDailyMinutes
                });
            }
        }
        // 检查时间段限制
        else if (!_settingsService.IsWithinAllowedTime())
        {
            if (!_isLocked)
            {
                _isLocked = true;
                _isActionExecuted = true;
                OutsideAllowedTime?.Invoke(this, new TimeSlotEventArgs
                {
                    Action = GetEffectiveAction()
                });
            }
        }
        // 不超时且在允许时间段内，解除锁定
        else if (_isLocked)
        {
            _isLocked = false;
            _isActionExecuted = false;
            ReleaseLimitShutdowns();
            _lastCheckTime = DateTime.UtcNow;
            if (!_isSessionLocked)
            {
                _appTrackerService?.ResumeTracking();
            }
            // 触发锁定解除事件
            LockReleased?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 重置锁定状态（重新启用限制检测）
    /// </summary>
    public void ResetLockState()
    {
        if (!_isRunning)
        {
            return;
        }

        _isLocked = false;
        _warningShown = false;
        _timeSlotWarningShown = false;
        _isActionExecuted = false;
        ReleaseLimitShutdowns();
        _lastCheckTime = DateTime.UtcNow;
        if (!_isSessionLocked)
        {
            _appTrackerService?.ResumeTracking();
        }
    }

    private void OnMonitorTick(object? sender, EventArgs e)
    {
        if (!_isRunning)
        {
            return;
        }

        // 获取生效的配置（考虑场景模板）
        var settings = _settingsService.GetEffectiveSettings();

        // 每30秒输出一次当前使用的配置（避免日志过多）
        if (_settingsService.Usage.TotalSeconds % 30 == 0)
        {
            var scenario = _settingsService.GetActiveScenario();
            System.Diagnostics.Debug.WriteLine($"[Monitor] Active config: {(scenario?.Name ?? "Default")}, MaxMinutes={settings.MaxDailyMinutes}");
        }

        var now = DateTime.UtcNow;

        // 定时关机检查（不受锁屏状态影响）
        if (settings.EnableScheduledShutdown)
        {
            CheckScheduledShutdown(settings);
        }

        // 如果处于锁屏状态，不积累时长
        if (_isLocked || _isSessionLocked)
        {
            _appTrackerService?.PauseTracking();
            _lastCheckTime = now;
            return;
        }

        // 检查日期变化，重置使用记录
        var currentUsage = _settingsService.Usage;
        if (currentUsage.Date != DateOnly.FromDateTime(DateTime.Today))
        {
            _settingsService.LoadUsage();
            _isLocked = false;
            _warningShown = false;
            _timeSlotWarningShown = false;
            _isActionExecuted = false;
        }

        // 更新实际活跃使用时长；空闲阈值内视为仍在使用，超过阈值后裁剪
        var idle = _appTrackerService?.GetIdleTime() ?? TimeSpan.Zero;
        var idleThreshold = _appTrackerService?.GetIdleThreshold()
            ?? TimeSpan.FromSeconds(Math.Max(0, settings.IdleTimeoutSeconds));
        var (_, activeDuration) = UsageMath.GetActiveInterval(
            _lastCheckTime, now, idle, idleThreshold);
        _lastCheckTime = now;
        _settingsService.AddUsageMilliseconds((long)activeDuration.TotalMilliseconds);
        UsageUpdated?.Invoke(this, new UsageUpdateEventArgs
        {
            TotalSeconds = _settingsService.Usage.TotalSeconds,
            RemainingMinutes = _settingsService.GetRemainingMinutes()
        });

        // 检查是否需要显示超时警告
        if (!_isLocked && !_warningShown && settings.EnableDailyLimit)
        {
            var remainingSeconds = GetRemainingSeconds();
            var warningSeconds = settings.TimeLimitWarningSeconds;

            if (remainingSeconds > 0 && remainingSeconds <= warningSeconds)
            {
                _warningShown = true;
                TimeLimitWarning?.Invoke(this, new TimeLimitWarningEventArgs
                {
                    RemainingSeconds = remainingSeconds,
                    Action = settings.ActionOnTimeLimit
                });
            }
        }

        // 检查是否需要显示时间段即将结束警告
        if (!_isLocked && !_timeSlotWarningShown && settings.EnableTimeSlotLimit)
        {
            var remainingSeconds = _settingsService.GetTimeSlotRemainingSeconds();
            var warningSeconds = settings.TimeLimitWarningSeconds;

            if (remainingSeconds > 0 && remainingSeconds <= warningSeconds)
            {
                _timeSlotWarningShown = true;
                TimeSlotWarning?.Invoke(this, new TimeSlotWarningEventArgs
                {
                    RemainingSeconds = remainingSeconds,
                    Action = settings.ActionOnTimeLimit
                });
            }
        }

        // 检查是否超时
        if (_settingsService.IsOverTimeLimit() && !_isLocked)
        {
            _isLocked = true;
            _isActionExecuted = true;
            TimeLimitReached?.Invoke(this, new TimeLimitEventArgs
            {
                UsedMinutes = _settingsService.Usage.TotalSeconds / 60,
                MaxMinutes = settings.MaxDailyMinutes
            });
        }

        // 检查时间段限制
        if (!_settingsService.IsWithinAllowedTime() && !_isLocked)
        {
            _isLocked = true;
            _isActionExecuted = true;
            OutsideAllowedTime?.Invoke(this, new TimeSlotEventArgs
            {
                Action = settings.ActionOnTimeLimit
            });
        }

        // 检查并阻止禁用的程序
        if (settings.EnableAppBlocking)
        {
            CheckBlockedApps(settings);
        }
    }

    /// <summary>
    /// 检查是否需要执行定时关机。时间已过但处于新的开机周期时也会执行。
    /// </summary>
    private void CheckScheduledShutdown(AppSettings settings)
    {
        if (!settings.EnableScheduledShutdown || settings.ScheduledShutdowns.Count == 0)
        {
            return;
        }

        var now = DateTime.Now;

        foreach (var schedule in settings.ScheduledShutdowns)
        {
            if (!schedule.IsEnabled)
            {
                continue;
            }

            var evaluation = _scheduledShutdownStateService.Evaluate(
                schedule,
                now,
                settings.ScheduledShutdownGraceSeconds);
            if (evaluation.Decision == ScheduledShutdownDecision.None)
            {
                continue;
            }

            // 已登记的关机要求由关机监督服务持续重试直到真正关机，这里不再重复触发。
            if (evaluation.Decision == ScheduledShutdownDecision.Execute &&
                ShutdownEnforcementService.HasDemand(GetScheduledShutdownDemandKey(schedule.Time)))
            {
                continue;
            }

            var args = new ScheduledShutdownEventArgs
            {
                Schedule = schedule,
                RemainingSeconds = evaluation.RemainingSeconds,
                Time = evaluation.Time
            };

            System.Diagnostics.Debug.WriteLine(
                $"[Monitor] 定时关机进入执行流程: {schedule.Time}, 剩余 {evaluation.RemainingSeconds} 秒");
            if (ScheduledShutdownDue is null)
            {
                // 没有界面负责倒计时时，宽限期一到就登记关机要求。
                if (evaluation.Decision == ScheduledShutdownDecision.Execute)
                {
                    DemandScheduledShutdown(schedule);
                }
            }
            else
            {
                ScheduledShutdownDue.Invoke(this, args);
            }

            return;
        }
    }

    /// <summary>
    /// 登记定时关机要求并立即发起关机。电脑没有真正关机时每秒重试，直到关机成功、
    /// 家长用密码取消、或该时间点当天不再需要关机。
    /// </summary>
    public void DemandScheduledShutdown(ScheduledShutdownTime schedule)
    {
        var scheduleKey = ScheduledShutdownStateService.GetScheduleKey(schedule.Time);
        ShutdownEnforcementService.Demand(
            GetScheduledShutdownDemandKey(schedule.Time),
            $"定时关机 {scheduleKey}",
            () => IsScheduledShutdownStillDue(scheduleKey));
    }

    public void CancelScheduledShutdown(ScheduledShutdownTime schedule)
    {
        _scheduledShutdownStateService.Cancel(schedule, DateTime.Now);
        ShutdownEnforcementService.Release(GetScheduledShutdownDemandKey(schedule.Time));
        UpdateNotifyIconTextForScheduledShutdown();
    }

    /// <summary>
    /// 每日使用时长达到上限：登记关机要求并立即发起关机，失败自动重试直到真正关机。
    /// </summary>
    public void DemandDailyLimitShutdown() =>
        DemandLimitShutdown(ShutdownEnforcementService.DailyLimitKey, "每日使用时长已达上限", timeSlot: false);

    /// <summary>
    /// 当前不在允许使用的时段内：登记关机要求并立即发起关机，失败自动重试直到真正关机。
    /// </summary>
    public void DemandTimeSlotShutdown() =>
        DemandLimitShutdown(ShutdownEnforcementService.TimeSlotKey, "当前不在允许使用的时段内", timeSlot: true);

    private static string GetScheduledShutdownDemandKey(string scheduleTime) =>
        ShutdownEnforcementService.ScheduledKeyPrefix + ScheduledShutdownStateService.GetScheduleKey(scheduleTime);

    private void DemandLimitShutdown(string key, string reason, bool timeSlot) =>
        ShutdownEnforcementService.Demand(key, reason, () => IsLimitShutdownStillDue(timeSlot));

    private void ReleaseLimitShutdowns()
    {
        ShutdownEnforcementService.Release(ShutdownEnforcementService.DailyLimitKey);
        ShutdownEnforcementService.Release(ShutdownEnforcementService.TimeSlotKey);
    }

    /// <summary>
    /// 关机要求只在规则仍然要求关机时有效：家长提高或关闭了限制、切换了超时动作后会立即停止重试。
    /// </summary>
    private bool IsLimitShutdownStillDue(bool timeSlot)
    {
        try
        {
            var settings = _settingsService.GetEffectiveSettings();
            if (settings.ActionOnTimeLimit != TimeLimitAction.Shutdown)
            {
                return false;
            }

            if (timeSlot)
            {
                return settings.EnableTimeSlotLimit && !_settingsService.IsWithinAllowedTime();
            }

            // 锁定状态下用量不会跨天重载，跨天后前一天的时长限制不再要求关机。
            return settings.EnableDailyLimit &&
                   _settingsService.Usage.Date == DateOnly.FromDateTime(DateTime.Today) &&
                   _settingsService.IsOverTimeLimit();
        }
        catch (Exception ex)
        {
            // 读不到当前配置时不能放弃关机，下一次尝试前会再检查。
            System.Diagnostics.Debug.WriteLine($"无法重新检查关机条件，继续关机: {ex.Message}");
            return true;
        }
    }

    private bool IsScheduledShutdownStillDue(string scheduleKey)
    {
        try
        {
            var now = DateTime.Now;
            var settings = _settingsService.GetEffectiveSettings();
            var schedule = settings.ScheduledShutdowns.FirstOrDefault(s =>
                string.Equals(ScheduledShutdownStateService.GetScheduleKey(s.Time), scheduleKey, StringComparison.OrdinalIgnoreCase));
            return settings.EnableScheduledShutdown && schedule is not null &&
                   ScheduledShutdownStateService.IsDueNow(schedule, now) &&
                   !_scheduledShutdownStateService.IsCancelled(schedule.Time, now);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"无法重新检查定时关机条件，继续关机: {ex.Message}");
            return true;
        }
    }

    private void UpdateNotifyIconTextForScheduledShutdown()
    {
        // UsageUpdated is already used by MainForm as the tray refresh signal.
        UsageUpdated?.Invoke(this, new UsageUpdateEventArgs
        {
            TotalSeconds = _settingsService.Usage.TotalSeconds,
            RemainingMinutes = _settingsService.GetRemainingMinutes()
        });
    }

    private void CheckBlockedApps(AppSettings settings)
    {
        var blockedApps = settings.BlockedApps
            .Where(a => a.IsEnabled)
            .ToList();

        foreach (var blockedApp in blockedApps)
        {
            try
            {
                var processes = Process.GetProcessesByName(blockedApp.ProcessName);
                foreach (var process in processes)
                {
                    try
                    {
                        // 如果指定了路径，进行精确匹配
                        if (!string.IsNullOrEmpty(blockedApp.ExecutablePath))
                        {
                            var processPath = TryGetProcessPath(process);
                            if (processPath == null || 
                                !processPath.Equals(blockedApp.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }
                        }

                        // 阻止进程
                        process.Kill();
                        blockedApp.BlockCount++;
                        _settingsService.SaveSettings();

                        AppBlocked?.Invoke(this, new BlockedAppEventArgs
                        {
                            BlockedApp = blockedApp,
                            ProcessName = process.ProcessName
                        });
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"无法终止进程 {process.ProcessName}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"检查进程 {blockedApp.ProcessName} 失败: {ex.Message}");
            }
        }
    }

    private static string? TryGetProcessPath(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 获取剩余秒数
    /// </summary>
    public int GetRemainingSeconds()
    {
        return _settingsService.GetRemainingSeconds();
    }

    public void Dispose()
    {
        _settingsService.SettingsChanged -= OnSettingsChanged;
        _monitorTimer.Dispose();
        _sessionWindow?.Dispose();
        _appTrackerService?.Dispose();
    }

    private void OnSessionLock()
    {
        _isSessionLocked = true;
        // 暂停应用追踪，避免锁屏期间错误累积前台时间
        _appTrackerService?.PauseTracking();
        // 重置 _lastCheckTime 以避免解锁时计算锁屏期间的时间
        _lastCheckTime = DateTime.UtcNow;
    }

    private void OnSessionUnlock()
    {
        if (!_isRunning)
        {
            return;
        }

        _isSessionLocked = false;
        _lastCheckTime = DateTime.UtcNow; // 防止解锁后计算锁屏期间的时间
        // 恢复应用追踪
        if (!_isLocked)
        {
            _appTrackerService?.ResumeTracking();
        }

        // 先检查日期变化，重置使用记录
        var currentUsage = _settingsService.Usage;
        if (currentUsage.Date != DateOnly.FromDateTime(DateTime.Today))
        {
            _settingsService.LoadUsage();
            _isLocked = false;
            _warningShown = false;
            _timeSlotWarningShown = false;
            _isActionExecuted = false;
        }

        // 如果已经执行过超时动作且仍然锁定，重新评估状态
        if (_isActionExecuted && _isLocked)
        {
            if (_settingsService.IsOverTimeLimit())
            {
                // 仍然超时，重新触发锁屏
                TimeLimitReached?.Invoke(this, new TimeLimitEventArgs
                {
                    UsedMinutes = _settingsService.Usage.TotalSeconds / 60,
                    MaxMinutes = _settingsService.Settings.MaxDailyMinutes
                });
            }
            else if (!_settingsService.IsWithinAllowedTime())
            {
                // 仍然在允许时间段外，重新触发锁屏
                OutsideAllowedTime?.Invoke(this, new TimeSlotEventArgs
                {
                    Action = GetEffectiveAction()
                });
            }
            else
            {
                // 已在允许时间段内且未超时，解除锁定状态
                _isLocked = false;
                _isActionExecuted = false;
                ReleaseLimitShutdowns();
                LockReleased?.Invoke(this, EventArgs.Empty);
            }
        }
        else
        {
            // 首次解锁，检查是否超时
            if (_settingsService.IsOverTimeLimit() && !_isLocked)
            {
                _isLocked = true;
                _isActionExecuted = true;
                TimeLimitReached?.Invoke(this, new TimeLimitEventArgs
                {
                    UsedMinutes = _settingsService.Usage.TotalSeconds / 60,
                    MaxMinutes = _settingsService.Settings.MaxDailyMinutes
                });
            }
            else if (!_settingsService.IsWithinAllowedTime() && !_isLocked)
            {
                _isLocked = true;
                _isActionExecuted = true;
                OutsideAllowedTime?.Invoke(this, new TimeSlotEventArgs
                {
                    Action = GetEffectiveAction()
                });
            }
        }
    }

    /// <summary>
    /// 当前生效的配置（考虑场景模板）所规定的超时动作。
    /// </summary>
    private TimeLimitAction GetEffectiveAction() =>
        _settingsService.GetEffectiveSettings().ActionOnTimeLimit;

    #region 会话通知窗口
    private class SessionNotificationWindow : NativeWindow, IDisposable
    {
        private const int WM_WTSSESSION_CHANGE = 0x02B1;
        private const int WTS_SESSION_LOCK = 0x7;
        private const int WTS_SESSION_UNLOCK = 0x8;
        private const int NOTIFY_FOR_THIS_SESSION = 0;
        private readonly Action _onUnlock;
        private readonly Action _onLock;
        private bool _isDisposed;

        [DllImport("wtsapi32.dll")]
        private static extern bool WTSRegisterSessionNotification(IntPtr hWnd, uint dwFlags);

        [DllImport("wtsapi32.dll")]
        private static extern bool WTSUnRegisterSessionNotification(IntPtr hWnd);

        public SessionNotificationWindow(Action onUnlock, Action onLock)
        {
            _onUnlock = onUnlock;
            _onLock = onLock;
            var cp = new CreateParams();
            CreateHandle(cp);
            WTSRegisterSessionNotification(Handle, NOTIFY_FOR_THIS_SESSION);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg == WM_WTSSESSION_CHANGE)
            {
                if (m.WParam.ToInt32() == WTS_SESSION_LOCK)
                {
                    _onLock?.Invoke();
                }
                else if (m.WParam.ToInt32() == WTS_SESSION_UNLOCK)
                {
                    _onUnlock?.Invoke();
                }
            }
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            if (Handle != IntPtr.Zero)
            {
                WTSUnRegisterSessionNotification(Handle);
                DestroyHandle();
            }
        }
    }

    #endregion
}

#region 事件参数类

public class TimeLimitEventArgs : EventArgs
{
    public int UsedMinutes { get; set; }
    public int MaxMinutes { get; set; }
}

public class TimeSlotEventArgs : EventArgs
{
    public TimeLimitAction Action { get; set; } = TimeLimitAction.LockScreen;
}

public class BlockedAppEventArgs : EventArgs
{
    public BlockedApp BlockedApp { get; set; } = null!;
    public string ProcessName { get; set; } = string.Empty;
}

public class UsageUpdateEventArgs : EventArgs
{
    public int TotalSeconds { get; set; }
    public int RemainingMinutes { get; set; }
}

public class TimeLimitWarningEventArgs : EventArgs
{
    public int RemainingSeconds { get; set; }
    public TimeLimitAction Action { get; set; }
}

public class TimeSlotWarningEventArgs : EventArgs
{
    public int RemainingSeconds { get; set; }
    public TimeLimitAction Action { get; set; }
}

public class ScheduledShutdownEventArgs : EventArgs
{
    public ScheduledShutdownTime Schedule { get; set; } = null!;
    public int RemainingSeconds { get; set; }
    public string Time { get; set; } = string.Empty;
}
    #endregion
