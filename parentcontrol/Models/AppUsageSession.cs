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
        ? (int)Math.Round((EndTime.Value - StartTime).TotalSeconds, MidpointRounding.AwayFromZero)
        : (int)Math.Round((DateTime.Now - StartTime).TotalSeconds, MidpointRounding.AwayFromZero);

    /// <summary>
    /// 这一段时间里窗口标题的变化（干什么的痕迹）。每条记“从几点起显示了什么标题”；
    /// 换了页面/文档/联系人就多一条。最多保留 MaxTitlesPerSession 条，单条截断，防止数据膨胀。
    /// </summary>
    public List<AppUsageTitle> Titles { get; set; } = new();

    /// <summary>
    /// 一个时段最多保留多少条标题变化
    /// </summary>
    public const int MaxTitlesPerSession = 50;

    /// <summary>
    /// 单条标题的最大长度
    /// </summary>
    public const int MaxTitleLength = 200;
}

/// <summary>
/// 时段里的一次窗口标题变化
/// </summary>
public class AppUsageTitle
{
    /// <summary>
    /// 从这个时间起显示了该标题
    /// </summary>
    public DateTime Time { get; set; }

    /// <summary>
    /// 窗口标题（浏览器里就是页面标题）
    /// </summary>
    public string Title { get; set; } = string.Empty;
}
