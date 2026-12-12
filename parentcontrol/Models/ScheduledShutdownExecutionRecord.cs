namespace parentcontrol.Models;

/// <summary>
/// 定时关机执行状态
/// </summary>
public class ScheduledShutdownExecutionState
{
    /// <summary>
    /// 状态所属日期
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// 今天已触发的定时关机记录
    /// </summary>
    public List<ScheduledShutdownExecutionRecord> Executions { get; set; } = new();
}

/// <summary>
/// 单个定时关机点的触发记录
/// </summary>
public class ScheduledShutdownExecutionRecord
{
    /// <summary>
    /// 计划时间（HH:mm）
    /// </summary>
    public string Time { get; set; } = string.Empty;

    /// <summary>
    /// 触发时间（UTC）
    /// </summary>
    public DateTime TriggeredAtUtc { get; set; }

    /// <summary>
    /// 触发时的 Windows 本次开机开始时间（UTC）
    /// </summary>
    public DateTime BootStartedAtUtc { get; set; }

    /// <summary>
    /// 宽限截止时间（UTC）。客户端重启后不重新计时。
    /// </summary>
    public DateTime DeadlineUtc { get; set; }

    /// <summary>
    /// 本条记录所属的 Windows 登录会话标识。同一次登录内启动的客户端取值相同；
    /// 电脑关机后重新开机或重新登录时会变化。
    /// </summary>
    public long LogonSessionId { get; set; }

    /// <summary>
    /// 家长取消时间（UTC）。取消当天该时间点不再执行。
    /// </summary>
    public DateTime? CancelledAtUtc { get; set; }
}
