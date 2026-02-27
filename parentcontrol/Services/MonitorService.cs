using System.Diagnostics;
using parentcontrol.Models;

namespace parentcontrol.Services;

/// <summary>
/// 监控服务 - 负责时长监控和程序阻止
/// </summary>
public class MonitorService : IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly System.Windows.Forms.Timer _monitorTimer;
    private bool _isRunning;
    private bool _isLocked;
    private bool _warningShown;
    private DateTime _lastCheckTime;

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
    /// 是否已锁定
    /// </summary>
    public bool IsLocked => _isLocked;

    /// <summary>
    /// 是否已显示警告
    /// </summary>
    public bool WarningShown => _warningShown;

    public MonitorService(SettingsService settingsService)
    {
        _settingsService = settingsService;
        _monitorTimer = new System.Windows.Forms.Timer();
        _monitorTimer.Tick += OnMonitorTick;
        _lastCheckTime = DateTime.Now;
        _warningShown = false;
    }

    public void Start()
    {
        if (_isRunning)
        {
            return;
        }

        _isRunning = true;
        _isLocked = false;
        _warningShown = false;
        _lastCheckTime = DateTime.Now;
        _monitorTimer.Interval = _settingsService.Settings.MonitorIntervalSeconds * 1000;
        _monitorTimer.Start();
    }

    /// <summary>
    /// 停止监控
    /// </summary>
    public void Stop()
    {
        _isRunning = false;
        _monitorTimer.Stop();
    }

    private void OnMonitorTick(object? sender, EventArgs e)
    {
        if (!_isRunning)
        {
            return;
        }

        var now = DateTime.Now;
        var elapsed = (int)(now - _lastCheckTime).TotalSeconds;
        _lastCheckTime = now;

        // 检查日期变化，重置使用记录
        var currentUsage = _settingsService.Usage;
        if (currentUsage.Date != DateOnly.FromDateTime(DateTime.Today))
        {
            _settingsService.LoadUsage();
            _isLocked = false;
            _warningShown = false;
        }

        // 更新使用时长
        _settingsService.AddUsageSeconds(elapsed);
        UsageUpdated?.Invoke(this, new UsageUpdateEventArgs
        {
            TotalSeconds = _settingsService.Usage.TotalSeconds,
            RemainingMinutes = _settingsService.GetRemainingMinutes()
        });

        // 检查是否需要显示超时警告
        if (!_isLocked && !_warningShown && _settingsService.Settings.EnableDailyLimit)
        {
            var remainingSeconds = GetRemainingSeconds();
            var warningSeconds = _settingsService.Settings.TimeLimitWarningSeconds;
            
            if (remainingSeconds > 0 && remainingSeconds <= warningSeconds)
            {
                _warningShown = true;
                TimeLimitWarning?.Invoke(this, new TimeLimitWarningEventArgs
                {
                    RemainingSeconds = remainingSeconds,
                    Action = _settingsService.Settings.ActionOnTimeLimit
                });
            }
        }

        // 检查是否超时
        if (_settingsService.IsOverTimeLimit() && !_isLocked)
        {
            _isLocked = true;
            TimeLimitReached?.Invoke(this, new TimeLimitEventArgs
            {
                UsedMinutes = _settingsService.Usage.TotalSeconds / 60,
                MaxMinutes = _settingsService.Settings.MaxDailyMinutes
            });
        }

        // 检查时间段限制
        if (!_settingsService.IsWithinAllowedTime() && !_isLocked)
        {
            _isLocked = true;
            OutsideAllowedTime?.Invoke(this, new TimeSlotEventArgs());
        }

        // 检查并阻止禁用的程序
        if (_settingsService.Settings.EnableAppBlocking)
        {
            CheckBlockedApps();
        }
    }

    private void CheckBlockedApps()
    {
        var blockedApps = _settingsService.Settings.BlockedApps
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
        if (!_settingsService.Settings.EnableDailyLimit)
        {
            return -1; // 无限制
        }
        var maxSeconds = _settingsService.Settings.MaxDailyMinutes * 60;
        var usedSeconds = _settingsService.Usage.TotalSeconds;
        return Math.Max(0, maxSeconds - usedSeconds);
    }

    public void Dispose()
    {
        _monitorTimer.Dispose();
    }
}

#region 事件参数类

public class TimeLimitEventArgs : EventArgs
{
    public int UsedMinutes { get; set; }
    public int MaxMinutes { get; set; }
}

public class TimeSlotEventArgs : EventArgs
{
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

#endregion
