namespace parentcontrol.Models;

/// <summary>
/// 场景中禁用的应用（支持特定时间段禁用）
/// </summary>
public class BlockedAppInScenario
{
    /// <summary>
    /// 程序名称（显示用）
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 进程名称（不含.exe）
    /// </summary>
    public string ProcessName { get; set; } = string.Empty;

    /// <summary>
    /// 可执行文件路径（可选，用于更精确匹配）
    /// </summary>
    public string? ExecutablePath { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 是否启用特定时间段限制（仅在指定时间段内禁用）
    /// </summary>
    public bool EnableBlockTimeSlots { get; set; } = false;

    /// <summary>
    /// 禁用时间段列表（仅当 EnableBlockTimeSlots 为 true 时生效）
    /// </summary>
    public List<TimeSlot> BlockTimeSlots { get; set; } = new();

    /// <summary>
    /// 阻止次数
    /// </summary>
    public int BlockCount { get; set; }

    public override string ToString()
    {
        return $"{Name} ({ProcessName})";
    }

    /// <summary>
    /// 检查当前时间是否在禁用时间段内
    /// </summary>
    public bool IsCurrentTimeBlocked()
    {
        if (!IsEnabled)
        {
            return false;
        }

        if (!EnableBlockTimeSlots || BlockTimeSlots.Count == 0)
        {
            return true; // 没有时间段限制，始终禁用
        }

        return BlockTimeSlots.Any(slot => slot.IsCurrentTimeInSlot());
    }
}