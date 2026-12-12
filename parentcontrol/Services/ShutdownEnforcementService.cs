using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace parentcontrol.Services;

/// <summary>
/// 应用内所有“必须执行到底”的关机的统一入口。
/// 关机要求登记后，只要电脑没有真正关机就会每秒重试，直到要求被取消或不再成立。
/// </summary>
public static class ShutdownEnforcementService
{
    public const string DailyLimitKey = "dailyLimit";
    public const string TimeSlotKey = "timeSlot";
    public const string RemoteCommandKey = "remote";
    public const string ScheduledKeyPrefix = "scheduled:";

    /// <summary>
    /// 两次关机尝试之间的间隔。进程在一次尝试后仍然存活，就说明上一次没有关成。
    /// </summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(1);

    private static readonly Lazy<ShutdownSupervisor> Current = new(() =>
        new ShutdownSupervisor(SystemActionService.TryShutdown, RetryInterval, Log));

    public static ILogger Logger { get; set; } = NullLogger.Instance;

    /// <summary>
    /// 登记关机要求并立即发起关机，失败会自动重试直到电脑真正关机。
    /// </summary>
    public static void Demand(string key, string reason, Func<bool>? isStillDue = null) =>
        Current.Value.Demand(key, reason, isStillDue);

    /// <summary>
    /// 取消关机要求。
    /// </summary>
    public static void Release(string key) => Current.Value.Release(key);

    public static bool HasDemand(string key) => Current.Value.HasDemand(key);

    private static void Log(string message) => Logger.LogInformation("{ShutdownMessage}", message);
}
