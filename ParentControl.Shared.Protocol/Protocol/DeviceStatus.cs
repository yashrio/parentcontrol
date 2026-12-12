using System.Text.Json;
using System.Text.Json.Serialization;

namespace ParentControl.Shared.Protocol;

/// <summary>
/// 消息类型枚举
/// </summary>
public enum MessageType
{
    /// <summary>
    /// 心跳消息
    /// </summary>
    Heartbeat,
    /// <summary>
    /// 状态上报
    /// </summary>
    Status,
    /// <summary>
    /// 远程指令
    /// </summary>
    Command,
    /// <summary>
    /// 配置更新
    /// </summary>
    Config,
    /// <summary>
    /// 设备响应
    /// </summary>
    Response,
    /// <summary>
    /// 查询历史使用记录
    /// </summary>
    QueryHistory
}

/// <summary>
/// 远程动作类型
/// </summary>
public enum RemoteActionType
{
    LockScreen,
    Shutdown,
    UpdateConfig,
    QueryUsageHistory,
    None,
    /// <summary>
    /// 启动开始菜单里的应用。数值只能在末尾追加，新旧的客户端和网页都按数值通信。
    /// </summary>
    LaunchApp
}

/// <summary>
/// 消息基类
/// </summary>
public class Message
{
    public MessageType Type { get; set; }
}

/// <summary>
/// 心跳消息
/// </summary>
public class HeartbeatMessage : Message
{
    public string DeviceId { get; set; } = string.Empty;
}

/// <summary>
/// 状态消息
/// </summary>
public class StatusMessage : Message
{
    public string DeviceId { get; set; } = string.Empty;
    public DeviceStatus? Status { get; set; }
}

/// <summary>
/// 远程指令消息
/// </summary>
public class CommandMessage : Message
{
    public string DeviceId { get; set; } = string.Empty;
    public RemoteActionType Action { get; set; }
    public object? Data { get; set; }
}

/// <summary>
/// 配置更新消息
/// </summary>
public class ConfigMessage : Message
{
    public string DeviceId { get; set; } = string.Empty;
    public object? Data { get; set; }
}

/// <summary>
/// 设备响应消息
/// </summary>
public class ResponseMessage : Message
{
    public string DeviceId { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// 对应指令携带的请求编号，由设备原样带回，供请求方把结果对回原请求。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RequestId { get; set; }
}

/// <summary>
/// 设备状态
/// </summary>
public class DeviceStatus
{
    public string DeviceId { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
    public bool IsLocked { get; set; }
    public DateTime LastSeen { get; set; }
    public int UsageSeconds { get; set; }
    public int RemainingSeconds { get; set; }
    public DateTime? SessionStartTime { get; set; }
    public int BlockCount { get; set; }

    // 配置摘要
    public int MaxDailyMinutes { get; set; }
    public bool EnableDailyLimit { get; set; }
    public bool EnableTimeSlotLimit { get; set; }
    public bool EnableAppBlocking { get; set; }
    public int MonitorIntervalSeconds { get; set; }
    public RemoteActionType ActionOnTimeLimit { get; set; }
    public int TimeLimitWarningSeconds { get; set; }
    public int TimeLimitActionDelaySeconds { get; set; }
    public int IdleTimeoutSeconds { get; set; }
    public int TimeSlotsCount { get; set; }
    public int BlockedAppsCount { get; set; }
    public List<TimeSlotInfo>? AllowedTimeSlots { get; set; }
    public List<BlockedAppInfo>? BlockedApps { get; set; }

    // 应用使用统计
    public List<AppUsageInfo>? AppUsages { get; set; }

    // 版本信息
    public string? Version { get; set; }

    // 场景模板信息
    public List<ScenarioTemplateInfo>? ScenarioTemplates { get; set; }
    public string? ActiveScenarioId { get; set; }

    // 定时关机信息
    public bool EnableScheduledShutdown { get; set; }
    public int ScheduledShutdownCount { get; set; }
    public int ScheduledShutdownGraceSeconds { get; set; }
    public List<ScheduledShutdownInfo>? ScheduledShutdowns { get; set; }

    // 自动更新设置
    public bool AutoCheckUpdate { get; set; } = true;
    public int UpdateCheckIntervalMinutes { get; set; } = 5;
    public string UpdateChannel { get; set; } = "stable";

    // 电脑上的应用列表（开始菜单里的快捷方式），可供远程启动
    public List<InstalledAppInfo>? InstalledApps { get; set; }
}

/// <summary>
/// 电脑上可供远程启动的应用。Id 由电脑端根据快捷方式位置生成，不包含路径信息。
/// </summary>
public class InstalledAppInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
}

/// <summary>
/// 场景模板信息（用于传输）
/// </summary>
public class ScenarioTemplateInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsEnabled { get; set; }
    public int MaxDailyMinutes { get; set; }
    public bool EnableDailyLimit { get; set; }
    public bool EnableTimeSlotLimit { get; set; }
    public int TimeSlotsCount { get; set; }
    public int BlockedAppsCount { get; set; }
    public List<TimeSlotInfo> AllowedTimeSlots { get; set; } = new();
    public List<BlockedAppInfo> BlockedApps { get; set; } = new();
    public int ActionOnTimeLimit { get; set; }
    public int TimeLimitWarningSeconds { get; set; }
    public int TimeLimitActionDelaySeconds { get; set; }
}

/// <summary>
/// 时间段信息（用于传输）
/// </summary>
public class TimeSlotInfo
{
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public List<int> DaysOfWeek { get; set; } = new() { 0, 1, 2, 3, 4, 5, 6 };
    public string Description { get; set; } = string.Empty;
}

/// <summary>
/// 禁用应用信息（用于传输）
/// </summary>
public class BlockedAppInfo
{
    public string Name { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool EnableBlockTimeSlots { get; set; }
    public List<TimeSlotInfo> BlockTimeSlots { get; set; } = new();
    public int BlockCount { get; set; }
}

/// <summary>
/// 定时关机信息（用于传输）
/// </summary>
public class ScheduledShutdownInfo
{
    public string Time { get; set; } = string.Empty;
    public List<int> DaysOfWeek { get; set; } = new();
    public bool IsEnabled { get; set; } = true;
    public string Description { get; set; } = string.Empty;
}

/// <summary>
/// 应用使用信息（用于传输）
/// </summary>
public class AppUsageInfo
{
    public string AppName { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }
    public int TotalSeconds { get; set; }
    public int ForegroundSeconds { get; set; }
    public int BackgroundSeconds { get; set; }
    public int RunningSeconds { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>
/// 查询历史使用记录请求消息
/// </summary>
public class QueryHistoryMessage : Message
{
    public string DeviceId { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
}

/// <summary>
/// 查询历史使用记录响应消息
/// </summary>
public class QueryHistoryResponse : Message
{
    public string DeviceId { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public DailyUsageRecord? UsageData { get; set; }
}

/// <summary>
/// 每日使用记录（用于历史数据传输）
/// </summary>
public class DailyUsageRecord
{
    public DateOnly Date { get; set; }
    public int TotalSeconds { get; set; }
    public DateTime? SessionStartTime { get; set; }
    public bool IsOverLimit { get; set; }
    public List<AppUsageItem> AppUsages { get; set; } = new();
}

/// <summary>
/// 应用使用项（用于历史数据传输）
/// </summary>
public class AppUsageItem
{
    public string AppName { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }
    public DateTime FirstStartTime { get; set; }
    public DateTime LastActiveTime { get; set; }
    public int TotalSeconds { get; set; }
    public int ForegroundSeconds { get; set; }
    public int BackgroundSeconds { get; set; }
    public List<AppUsageSession> Sessions { get; set; } = new();
    public bool IsActive { get; set; }
}

/// <summary>
/// 应用使用会话（用于历史数据传输）
/// </summary>
public class AppUsageSession
{
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int DurationSeconds { get; set; }
}
