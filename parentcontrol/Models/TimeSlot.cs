namespace parentcontrol.Models;

/// <summary>
/// 允许使用的时间段
/// </summary>
public class TimeSlot
{
    /// <summary>
    /// 开始时间（仅时分）
    /// </summary>
    public TimeOnly StartTime { get; set; }

    /// <summary>
    /// 结束时间（仅时分）
    /// </summary>
    public TimeOnly EndTime { get; set; }

    /// <summary>
    /// 适用的一周中的日期（0=周日, 1=周一, ..., 6=周六）
    /// </summary>
    public List<int> DaysOfWeek { get; set; } = new() { 0, 1, 2, 3, 4, 5, 6 };

    /// <summary>
    /// 时间段描述
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// 检查当前时间是否在此时间段内
    /// </summary>
    public bool IsCurrentTimeInSlot()
    {
        var now = DateTime.Now;
        var currentTime = TimeOnly.FromDateTime(now);
        
        // 检查是否在适用日期
        if (!DaysOfWeek.Contains((int)now.DayOfWeek))
        {
            return false;
        }

        // 检查是否在时间范围内
        if (StartTime <= EndTime)
        {
            return currentTime >= StartTime && currentTime <= EndTime;
        }
        else
        {
            // 跨午夜的情况
            return currentTime >= StartTime || currentTime <= EndTime;
        }
    }

    public override string ToString()
    {
        var days = string.Join(",", DaysOfWeek.OrderBy(d => d).Select(d => 
            d switch
            {
                0 => "日",
                1 => "一",
                2 => "二",
                3 => "三",
                4 => "四",
                5 => "五",
                6 => "六",
                _ => d.ToString()
            }));
        return $"{StartTime:HH:mm} - {EndTime:HH:mm} (周{days})";
    }
}
