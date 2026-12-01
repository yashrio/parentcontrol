namespace parentcontrol.Models;

/// <summary>
/// 应用使用记录项
/// </summary>
public class AppUsageItem
{
    /// <summary>
    /// 应用名称（从窗口标题或进程名获取）
    /// </summary>
    public string AppName { get; set; } = string.Empty;

    /// <summary>
    /// 进程名称
    /// </summary>
    public string ProcessName { get; set; } = string.Empty;

    /// <summary>
    /// 可执行文件路径
    /// </summary>
    public string? ExecutablePath { get; set; }

    /// <summary>
    /// 稳定统计键。优先使用可执行文件路径，旧数据退回进程名。
    /// </summary>
    public string UsageKey { get; set; } = string.Empty;

    /// <summary>
    /// 首次启动时间
    /// </summary>
    public DateTime FirstStartTime { get; set; }

    /// <summary>
    /// 最后活跃时间
    /// </summary>
    public DateTime LastActiveTime { get; set; }

    /// <summary>
    /// 前台使用时长（秒）- 应用处于活动窗口且用户未空闲的时间
    /// </summary>
    public int ForegroundSeconds
    {
        get => (int)Math.Round(ForegroundMilliseconds / 1000.0, MidpointRounding.AwayFromZero);
        set => ForegroundMilliseconds = value * 1000L;
    }

    /// <summary>
    /// 前台使用时长（毫秒），精度高于兼容用的秒字段。
    /// </summary>
    public long ForegroundMilliseconds { get; set; }

    /// <summary>
    /// 后台使用时长（秒）- 进程运行但不在前台的时间
    /// </summary>
    public int BackgroundSeconds
    {
        get => (int)Math.Round(BackgroundMilliseconds / 1000.0, MidpointRounding.AwayFromZero);
        set => BackgroundMilliseconds = value * 1000L;
    }

    /// <summary>
    /// 后台运行时长（毫秒）。这是诊断数据，不计入应用使用时长。
    /// </summary>
    public long BackgroundMilliseconds { get; set; }

    /// <summary>
    /// 应用使用时长（秒），等同于前台活跃时长。
    /// </summary>
    public int TotalSeconds => ForegroundSeconds;

    /// <summary>
    /// 进程运行时长（秒），包含前台活跃和后台运行，仅用于诊断。
    /// </summary>
    public int RunningSeconds => ForegroundSeconds + BackgroundSeconds;

    /// <summary>
    /// 使用时间段列表
    /// </summary>
    public List<AppUsageSession> Sessions { get; set; } = new();

    /// <summary>
    /// 当前是否活跃
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// 格式化显示总时长
    /// </summary>
    public string FormattedUsage => FormatDuration(TotalSeconds);

    /// <summary>
    /// 格式化显示前台时长
    /// </summary>
    public string FormattedForegroundUsage => FormatDuration(ForegroundSeconds);

    /// <summary>
    /// 格式化显示后台时长
    /// </summary>
    public string FormattedBackgroundUsage => FormatDuration(BackgroundSeconds);

    /// <summary>
    /// 格式化显示进程运行时长（诊断用）
    /// </summary>
    public string FormattedRunningUsage => FormatDuration(RunningSeconds);

    private static string FormatDuration(int seconds)
    {
        var hours = seconds / 3600;
        var minutes = (seconds % 3600) / 60;
        if (hours > 0)
        {
            return $"{hours}小时{minutes}分";
        }
            return seconds < 60 ? $"{seconds}秒" : $"{minutes}分钟";
    }
}
