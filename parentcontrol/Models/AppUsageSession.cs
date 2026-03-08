namespace parentcontrol.Models;

/// <summary>
/// 应用使用会话
/// </summary>
public class AppUsageSession
{
    /// <summary>
    /// 开始时间
    /// </summary>
    public DateTime StartTime { get; set; }

    /// <summary>
    /// 结束时间（如果仍在使用则为 null）
    /// </summary>
    public DateTime? EndTime { get; set; }

    /// <summary>
    /// 时长（秒）
    /// </summary>
    public int DurationSeconds => EndTime.HasValue
        ? (int)(EndTime.Value - StartTime).TotalSeconds
        : (int)(DateTime.Now - StartTime).TotalSeconds;
}
