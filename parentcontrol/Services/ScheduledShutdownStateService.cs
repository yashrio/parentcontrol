using System.Text.Json;
using parentcontrol.Models;

namespace parentcontrol.Services;

/// <summary>
/// Persists scheduled-shutdown countdown, execution, and parent cancellation state.
/// </summary>
public class ScheduledShutdownStateService
{
    private readonly string _stateFilePath;
    private readonly object _syncRoot = new();
    private readonly Func<TimeSpan> _uptimeProvider;
    private ScheduledShutdownExecutionState _state;

    public ScheduledShutdownStateService(
        string? stateFilePath = null,
        Func<TimeSpan>? uptimeProvider = null)
    {
        _stateFilePath = stateFilePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "ParentControl",
            "state",
            "scheduled-shutdown.json");
        _uptimeProvider = uptimeProvider
            ?? (() => TimeSpan.FromMilliseconds(Environment.TickCount64));
        _state = LoadState();
    }

    public ScheduledShutdownEvaluation Evaluate(
        ScheduledShutdownTime schedule,
        DateTime now,
        int graceSeconds)
    {
        lock (_syncRoot)
        {
            if (!schedule.IsEnabled || !TimeOnly.TryParse(schedule.Time, out var scheduledTime))
            {
                return ScheduledShutdownEvaluation.None;
            }

            var dayOfWeek = (int)now.DayOfWeek;
            if (schedule.DaysOfWeek.Count > 0 && !schedule.DaysOfWeek.Contains(dayOfWeek))
            {
                return ScheduledShutdownEvaluation.None;
            }

            if (now.Date.Add(scheduledTime.ToTimeSpan()) > now)
            {
                return ScheduledShutdownEvaluation.None;
            }

            EnsureTodayState(now);
            var record = FindRecord(scheduledTime);
            if (record?.CancelledAtUtc is not null)
            {
                return ScheduledShutdownEvaluation.None;
            }

            var nowUtc = now.ToUniversalTime();
            var currentBootStartedAtUtc = GetCurrentBootStartedAtUtc(now);
            var grace = TimeSpan.FromSeconds(Math.Max(0, graceSeconds));

            if (record is null)
            {
                record = CreateRecord(scheduledTime, nowUtc, currentBootStartedAtUtc, grace);
                _state.Executions.Add(record);
                SaveState();
            }
            else if (IsDifferentBoot(record, currentBootStartedAtUtc))
            {
                // A Windows reboot receives a fresh grace period so a parent can react.
                ResetRecord(record, nowUtc, currentBootStartedAtUtc, grace);
                SaveState();
            }
            else if (record.DeadlineUtc == default)
            {
                // Compatibility with state files written by the previous version.
                record.DeadlineUtc = nowUtc.Add(grace);
                SaveState();
            }

            if (record.ExecutedAtUtc is not null)
            {
                return ScheduledShutdownEvaluation.None;
            }

            var remaining = record.DeadlineUtc - nowUtc;
            return remaining > TimeSpan.Zero
                ? new ScheduledShutdownEvaluation(
                    ScheduledShutdownDecision.StartCountdown,
                    (int)Math.Ceiling(remaining.TotalSeconds),
                    record.Time)
                : new ScheduledShutdownEvaluation(
                    ScheduledShutdownDecision.Execute,
                    0,
                    record.Time);
        }
    }

    public void MarkExecuted(ScheduledShutdownTime schedule, DateTime now)
    {
        lock (_syncRoot)
        {
            if (!TimeOnly.TryParse(schedule.Time, out var scheduledTime))
            {
                return;
            }

            EnsureTodayState(now);
            var record = FindRecord(scheduledTime) ?? CreateRecord(
                scheduledTime,
                now.ToUniversalTime(),
                GetCurrentBootStartedAtUtc(now),
                TimeSpan.Zero);
            if (FindRecord(scheduledTime) is null)
            {
                _state.Executions.Add(record);
            }

            var nowUtc = now.ToUniversalTime();
            record.TriggeredAtUtc = nowUtc;
            record.BootStartedAtUtc = GetCurrentBootStartedAtUtc(now);
            record.ExecutedAtUtc = nowUtc;
            SaveState();
        }
    }

    public void Cancel(ScheduledShutdownTime schedule, DateTime now)
    {
        lock (_syncRoot)
        {
            if (!TimeOnly.TryParse(schedule.Time, out var scheduledTime))
            {
                return;
            }

            EnsureTodayState(now);
            var nowUtc = now.ToUniversalTime();
            var record = FindRecord(scheduledTime) ?? CreateRecord(
                scheduledTime,
                nowUtc,
                GetCurrentBootStartedAtUtc(now),
                TimeSpan.Zero);
            if (FindRecord(scheduledTime) is null)
            {
                _state.Executions.Add(record);
            }

            record.CancelledAtUtc = nowUtc;
            record.ExecutedAtUtc = null;
            SaveState();
        }
    }

    private static ScheduledShutdownExecutionRecord CreateRecord(
        TimeOnly scheduledTime,
        DateTime nowUtc,
        DateTime bootStartedAtUtc,
        TimeSpan grace) => new()
    {
        Time = scheduledTime.ToString("HH:mm"),
        TriggeredAtUtc = nowUtc,
        BootStartedAtUtc = bootStartedAtUtc,
        DeadlineUtc = nowUtc.Add(grace)
    };

    private static void ResetRecord(
        ScheduledShutdownExecutionRecord record,
        DateTime nowUtc,
        DateTime bootStartedAtUtc,
        TimeSpan grace)
    {
        record.TriggeredAtUtc = nowUtc;
        record.BootStartedAtUtc = bootStartedAtUtc;
        record.DeadlineUtc = nowUtc.Add(grace);
        record.ExecutedAtUtc = null;
    }

    private ScheduledShutdownExecutionRecord? FindRecord(TimeOnly scheduledTime)
    {
        var key = scheduledTime.ToString("HH:mm");
        return _state.Executions.FirstOrDefault(record =>
            string.Equals(record.Time, key, StringComparison.OrdinalIgnoreCase));
    }

    private void EnsureTodayState(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        if (_state.Date == today)
        {
            return;
        }

        _state = new ScheduledShutdownExecutionState { Date = today };
        SaveState();
    }

    private DateTime GetCurrentBootStartedAtUtc(DateTime now) =>
        now.ToUniversalTime() - _uptimeProvider();

    private static bool IsDifferentBoot(
        ScheduledShutdownExecutionRecord record,
        DateTime currentBootStartedAtUtc) =>
        Math.Abs((currentBootStartedAtUtc - record.BootStartedAtUtc).TotalSeconds) > 2;

    private ScheduledShutdownExecutionState LoadState()
    {
        try
        {
            if (!File.Exists(_stateFilePath))
            {
                return new ScheduledShutdownExecutionState
                {
                    Date = DateOnly.FromDateTime(DateTime.Today)
                };
            }

            var state = JsonSerializer.Deserialize<ScheduledShutdownExecutionState>(
                File.ReadAllText(_stateFilePath));
            if (state is null)
            {
                return new ScheduledShutdownExecutionState
                {
                    Date = DateOnly.FromDateTime(DateTime.Today)
                };
            }

            NormalizeLegacyRecords(state);
            return state;
        }
        catch
        {
            return new ScheduledShutdownExecutionState
            {
                Date = DateOnly.FromDateTime(DateTime.Today)
            };
        }
    }

    private static void NormalizeLegacyRecords(ScheduledShutdownExecutionState state)
    {
        foreach (var record in state.Executions)
        {
            if (record.ExecutedAtUtc is null &&
                record.DeadlineUtc == default &&
                record.TriggeredAtUtc != default)
            {
                // Older versions wrote TriggeredAtUtc immediately before shutdown.
                record.ExecutedAtUtc = record.TriggeredAtUtc;
            }
        }
    }

    private void SaveState()
    {
        try
        {
            var directory = Path.GetDirectoryName(_stateFilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var temporaryPath = $"{_stateFilePath}.{Environment.ProcessId}.tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(_state));
            File.Move(temporaryPath, _stateFilePath, overwrite: true);
        }
        catch
        {
            // A failed bookkeeping write must not prevent shutdown enforcement.
        }
    }
}

public enum ScheduledShutdownDecision
{
    None,
    StartCountdown,
    Execute
}

public sealed record ScheduledShutdownEvaluation(
    ScheduledShutdownDecision Decision,
    int RemainingSeconds,
    string Time)
{
    public static readonly ScheduledShutdownEvaluation None =
        new(ScheduledShutdownDecision.None, 0, string.Empty);
}
