using parentcontrol.Models;

namespace parentcontrol.Services;

/// <summary>
/// 统一的配置边界值与归一化工具，确保 PC 端与 Web 端校验规则完全一致。
/// </summary>
public static class SettingsNormalizer
{
    public const int MinDailyMinutes = 1;
    public const int MaxDailyMinutes = 1440;
    public const int MinMonitorIntervalSeconds = 1;
    public const int MaxMonitorIntervalSeconds = 60;
    public const int MinWarningSeconds = 0;
    public const int MaxWarningSeconds = 600;
    public const int MinActionDelaySeconds = 0;
    public const int MaxActionDelaySeconds = 3600;
    public const int MinIdleTimeoutSeconds = 0;
    public const int MaxIdleTimeoutSeconds = 3600;
    public const int MinShutdownGraceSeconds = 0;
    public const int MaxShutdownGraceSeconds = 300;
    public const int MinUpdateIntervalMinutes = 1;
    public const int MaxUpdateIntervalMinutes = 1440;

    public static int ClampDailyMinutes(int value) => Math.Clamp(value, MinDailyMinutes, MaxDailyMinutes);
    public static int ClampMonitorIntervalSeconds(int value) => Math.Clamp(value, MinMonitorIntervalSeconds, MaxMonitorIntervalSeconds);
    public static int ClampWarningSeconds(int value) => Math.Clamp(value, MinWarningSeconds, MaxWarningSeconds);
    public static int ClampActionDelaySeconds(int value) => Math.Clamp(value, MinActionDelaySeconds, MaxActionDelaySeconds);
    public static int ClampIdleTimeoutSeconds(int value) => Math.Clamp(value, MinIdleTimeoutSeconds, MaxIdleTimeoutSeconds);
    public static int ClampShutdownGraceSeconds(int value) => Math.Clamp(value, MinShutdownGraceSeconds, MaxShutdownGraceSeconds);
    public static int ClampUpdateIntervalMinutes(int value) => Math.Clamp(value, MinUpdateIntervalMinutes, MaxUpdateIntervalMinutes);

    public static string NormalizeProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return string.Empty;
        }

        var normalized = processName.Trim();
        while (normalized.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[..^4].Trim();
        }

        return normalized;
    }

    public static string NormalizeUpdateChannel(string? channel) =>
        string.Equals(channel?.Trim(), "beta", StringComparison.OrdinalIgnoreCase) ? "beta" : "stable";

    public static List<int> NormalizeDaysOfWeek(IEnumerable<int>? days)
    {
        if (days is null)
        {
            return new List<int>();
        }

        return days.Where(d => d is >= 0 and <= 6).Distinct().OrderBy(d => d).ToList();
    }

    public static void NormalizeTimeSlots(List<TimeSlot>? slots)
    {
        if (slots is null)
        {
            return;
        }

        foreach (var slot in slots)
        {
            slot.DaysOfWeek = NormalizeDaysOfWeek(slot.DaysOfWeek);
            slot.Description ??= string.Empty;
        }
    }

    public static void NormalizeSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        settings.MaxDailyMinutes = ClampDailyMinutes(settings.MaxDailyMinutes);
        settings.MonitorIntervalSeconds = ClampMonitorIntervalSeconds(settings.MonitorIntervalSeconds);
        settings.TimeLimitWarningSeconds = ClampWarningSeconds(settings.TimeLimitWarningSeconds);
        settings.TimeLimitActionDelaySeconds = ClampActionDelaySeconds(settings.TimeLimitActionDelaySeconds);
        settings.IdleTimeoutSeconds = ClampIdleTimeoutSeconds(settings.IdleTimeoutSeconds);
        settings.ScheduledShutdownGraceSeconds = ClampShutdownGraceSeconds(settings.ScheduledShutdownGraceSeconds);
        settings.UpdateCheckIntervalMinutes = ClampUpdateIntervalMinutes(settings.UpdateCheckIntervalMinutes);
        settings.UpdateChannel = NormalizeUpdateChannel(settings.UpdateChannel);
        if (!Enum.IsDefined(settings.ActionOnTimeLimit))
        {
            settings.ActionOnTimeLimit = TimeLimitAction.LockScreen;
        }

        NormalizeTimeSlots(settings.AllowedTimeSlots);

        foreach (var app in settings.BlockedApps)
        {
            app.ProcessName = NormalizeProcessName(app.ProcessName);
            app.Name = string.IsNullOrWhiteSpace(app.Name) ? app.ProcessName : app.Name.Trim();
            app.ExecutablePath = string.IsNullOrWhiteSpace(app.ExecutablePath) ? null : app.ExecutablePath.Trim();
        }

        foreach (var shutdown in settings.ScheduledShutdowns)
        {
            shutdown.DaysOfWeek = NormalizeDaysOfWeek(shutdown.DaysOfWeek);
            shutdown.Description ??= string.Empty;
        }

        foreach (var scenario in settings.ScenarioTemplates)
        {
            NormalizeScenario(scenario);
        }
    }

    public static void NormalizeScenario(ScenarioTemplate scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        scenario.Name = string.IsNullOrWhiteSpace(scenario.Name) ? "新场景" : scenario.Name.Trim();
        scenario.MaxDailyMinutes = ClampDailyMinutes(scenario.MaxDailyMinutes);
        scenario.TimeLimitWarningSeconds = ClampWarningSeconds(scenario.TimeLimitWarningSeconds);
        scenario.TimeLimitActionDelaySeconds = ClampActionDelaySeconds(scenario.TimeLimitActionDelaySeconds);
        if (!Enum.IsDefined(scenario.ActionOnTimeLimit))
        {
            scenario.ActionOnTimeLimit = TimeLimitAction.LockScreen;
        }

        NormalizeTimeSlots(scenario.AllowedTimeSlots);

        foreach (var app in scenario.BlockedApps)
        {
            app.ProcessName = NormalizeProcessName(app.ProcessName);
            app.Name = string.IsNullOrWhiteSpace(app.Name) ? app.ProcessName : app.Name.Trim();
            app.ExecutablePath = string.IsNullOrWhiteSpace(app.ExecutablePath) ? null : app.ExecutablePath.Trim();
            NormalizeTimeSlots(app.BlockTimeSlots);
        }
    }
}
