namespace parentcontrol.Models;

/// <summary>
/// 每日使用记录
/// </summary>
public class DailyUsageRecord
{
    /// <summary>
    /// 日期
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// 累计使用时长（秒）
    /// </summary>
    public int TotalSeconds { get; set; }

    /// <summary>
    /// 会话开始时间
    /// </summary>
    public DateTime? SessionStartTime { get; set; }

    /// <summary>
    /// 是否超时
    /// </summary>
    public bool IsOverLimit { get; set; }

    /// <summary>
    /// 格式化显示使用时长
    /// </summary>
    public string FormattedUsage
    {
        get
        {
            var hours = TotalSeconds / 3600;
            var minutes = (TotalSeconds % 3600) / 60;
            var seconds = TotalSeconds % 60;
            if (hours > 0)
            {
                return $"{hours}小时{minutes}分钟";
            }
            return $"{minutes}分钟{seconds}秒";
        }
    }

    /// <summary>
    /// 获取今日使用记录
    /// </summary>
    public static DailyUsageRecord GetToday()
    {
        return new DailyUsageRecord
        {
            Date = DateOnly.FromDateTime(DateTime.Today)
        };
    }
}
