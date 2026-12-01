using System;
using System.Collections.Generic;
using System.Linq;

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
    public int TotalSeconds
    {
        get => (int)Math.Round(TotalMilliseconds / 1000.0, MidpointRounding.AwayFromZero);
        set => TotalMilliseconds = value * 1000L;
    }

    /// <summary>
    /// 累计使用时长（毫秒），精度高于兼容用的秒字段。
    /// </summary>
    public long TotalMilliseconds { get; set; }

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
    /// 应用使用记录列表
    /// </summary>
    public List<AppUsageItem> AppUsages { get; set; } = new();

    /// <summary>
    /// 获取指定应用的使用记录
    /// </summary>
    public AppUsageItem? GetAppUsage(string processName) =>
        AppUsages.FirstOrDefault(a => a.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 获取今日使用最多的应用
    /// </summary>
    public List<AppUsageItem> GetTopApps(int count = 5) =>
        AppUsages.OrderByDescending(a => a.TotalSeconds).Take(count).ToList();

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
