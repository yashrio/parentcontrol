using System.Text.Json.Serialization;

namespace parentcontrol.Models;

/// <summary>
/// 超时动作类型
/// </summary>
public enum TimeLimitAction
{
    /// <summary>
    /// 锁定屏幕
    /// </summary>
    LockScreen,
    
    /// <summary>
    /// 关机
    /// </summary>
    Shutdown
}

/// <summary>
/// 应用程序设置
/// </summary>
public class AppSettings
{
    /// <summary>
    /// 管理员密码（SHA256哈希）
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>
    /// 每天最大使用时长（分钟）
    /// </summary>
    public int MaxDailyMinutes { get; set; } = 120;

    /// <summary>
    /// 是否启用每日时长限制
    /// </summary>
    public bool EnableDailyLimit { get; set; } = true;

    /// <summary>
    /// 允许使用的时间段列表
    /// </summary>
    public List<TimeSlot> AllowedTimeSlots { get; set; } = new();

    /// <summary>
    /// 是否启用时间段限制
    /// </summary>
    public bool EnableTimeSlotLimit { get; set; } = false;

    /// <summary>
    /// 禁用的程序列表
    /// </summary>
    public List<BlockedApp> BlockedApps { get; set; } = new();

    /// <summary>
    /// 是否启用程序限制
    /// </summary>
    public bool EnableAppBlocking { get; set; } = true;

    /// <summary>
    /// 监控间隔（秒）
    /// </summary>
    public int MonitorIntervalSeconds { get; set; } = 5;

    /// <summary>
    /// 超时时的动作
    /// </summary>
    public TimeLimitAction ActionOnTimeLimit { get; set; } = TimeLimitAction.LockScreen;

    /// <summary>
    /// 超时前提醒时间（秒）
    /// </summary>
    public int TimeLimitWarningSeconds { get; set; } = 60;

    /// <summary>
    /// 超时后倒计时弹窗时间（秒），0表示立即执行不弹窗
    /// </summary>
    public int TimeLimitActionDelaySeconds { get; set; } = 60;

    /// <summary>
    /// 用户输入空闲多久后停止计入使用时长（秒），0表示不启用空闲检测
    /// </summary>
    public int IdleTimeoutSeconds { get; set; } = 300;

    // 自动更新设置
    /// <summary>
    /// 是否自动检查更新
    /// </summary>
    public bool AutoCheckUpdate { get; set; } = true;

    /// <summary>
    /// 更新检查间隔（分钟）
    /// </summary>
    public int UpdateCheckIntervalMinutes { get; set; } = 5;

    /// <summary>
    /// 上次检查更新时间
    /// </summary>
    public DateTime? LastUpdateCheck { get; set; }

    /// <summary>
    /// 更新通道（stable, beta）
    /// </summary>
    public string UpdateChannel { get; set; } = "stable";

    /// <summary>
    /// 已跳过的版本号
    /// </summary>
    public string SkippedVersion { get; set; } = string.Empty;

    // 静默下载和分离升级设置
    /// <summary>
    /// 是否有待安装的新版本
    /// </summary>
    public bool HasPendingUpdate { get; set; } = false;

    /// <summary>
    /// 已下载的版本号
    /// </summary>
    public string DownloadedVersion { get; set; } = string.Empty;

    /// <summary>
    /// 新版本文件路径
    /// </summary>
    public string UpdateFilePath { get; set; } = string.Empty;

    /// <summary>
    /// 是否自动安装更新（由SysMonitorPct完成）
    /// </summary>
    public bool AutoInstallUpdate { get; set; } = true;

    // 场景模板设置
    /// <summary>
    /// 场景模板列表
    /// </summary>
    public List<ScenarioTemplate> ScenarioTemplates { get; set; } = new();

    /// <summary>
    /// 当前激活的场景ID（null表示使用全局默认配置）
    /// </summary>
    public string? ActiveScenarioId { get; set; }

    // 定时关机设置
    /// <summary>
    /// 是否启用定时关机
    /// </summary>
    public bool EnableScheduledShutdown { get; set; } = false;

    /// <summary>
    /// 定时关机时间列表
    /// </summary>
    public List<ScheduledShutdownTime> ScheduledShutdowns { get; set; } = new();

    /// <summary>
    /// 定时关机宽限时间（秒），0表示立即关机
    /// </summary>
    public int ScheduledShutdownGraceSeconds { get; set; } = 60;

    // 远程查看屏幕设置
    /// <summary>
    /// 是否允许从网页查看这台电脑的屏幕。只能在电脑上修改，远程配置不会覆盖它。
    /// </summary>
    public bool AllowRemoteScreenView { get; set; } = true;
}

/// <summary>
/// 定时关机时间
/// </summary>
public class ScheduledShutdownTime
{
    /// <summary>
    /// 关机时间（HH:mm 格式）
    /// </summary>
    public string Time { get; set; } = "00:00";

    /// <summary>
    /// 适用星期（0=Sunday, 6=Saturday），空列表表示每天
    /// </summary>
    public List<int> DaysOfWeek { get; set; } = new() { 0, 1, 2, 3, 4, 5, 6 };

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 描述
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// 显示文本
    /// </summary>
    public override string ToString()
    {
        var dayNames = new[] { "日", "一", "二", "三", "四", "五", "六" };
        var daysText = DaysOfWeek.Count == 7 ? "每天"
            : DaysOfWeek.Count == 0 ? "无"
            : string.Join("、", DaysOfWeek.Select(d => $"周{dayNames[d]}"));
        var desc = string.IsNullOrEmpty(Description) ? "" : $" ({Description})";
        return $"{Time}  {daysText}{desc}";
    }
}
