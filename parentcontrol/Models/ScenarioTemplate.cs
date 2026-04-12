namespace parentcontrol.Models;

/// <summary>
/// 使用场景模板
/// </summary>
public class ScenarioTemplate
{
    /// <summary>
    /// 唯一标识
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 场景名称
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 场景描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 使用时长限制（分钟）
    /// </summary>
    public int MaxDailyMinutes { get; set; } = 120;

    /// <summary>
    /// 是否启用每日时长限制
    /// </summary>
    public bool EnableDailyLimit { get; set; } = true;

    /// <summary>
    /// 是否启用时间段限制
    /// </summary>
    public bool EnableTimeSlotLimit { get; set; } = false;

    /// <summary>
    /// 允许使用的时间段列表
    /// </summary>
    public List<TimeSlot> AllowedTimeSlots { get; set; } = new();

    /// <summary>
    /// 超时时的动作
    /// </summary>
    public TimeLimitAction ActionOnTimeLimit { get; set; } = TimeLimitAction.LockScreen;

    /// <summary>
    /// 超时前提醒时间（秒）
    /// </summary>
    public int TimeLimitWarningSeconds { get; set; } = 60;

    /// <summary>
    /// 超时后倒计时弹窗时间（秒）
    /// </summary>
    public int TimeLimitActionDelaySeconds { get; set; } = 60;

    /// <summary>
    /// 禁用应用列表（场景特定的）
    /// </summary>
    public List<BlockedAppInScenario> BlockedApps { get; set; } = new();

    public override string ToString()
    {
        return Name;
    }
}