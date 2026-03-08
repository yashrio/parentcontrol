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
    /// 首次启动时间
    /// </summary>
    public DateTime FirstStartTime { get; set; }

    /// <summary>
    /// 最后活跃时间
    /// </summary>
    public DateTime LastActiveTime { get; set; }

    /// <summary>
    /// 累计使用时长（秒）
    /// </summary>
    public int TotalSeconds { get; set; }

    /// <summary>
    /// 使用时间段列表
    /// </summary>
    public List<AppUsageSession> Sessions { get; set; } = new();

    /// <summary>
    /// 当前是否活跃
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// 格式化显示时长
    /// </summary>
    public string FormattedUsage
    {
        get
        {
            var hours = TotalSeconds / 3600;
            var minutes = (TotalSeconds % 3600) / 60;
            if (hours > 0)
            {
                return $"{hours}小时{minutes}分";
            }
            return $"{minutes}分钟";
        }
    }
}
