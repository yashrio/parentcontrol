using System.Runtime.InteropServices;
using System.Text.Json;
using parentcontrol.Models;

namespace parentcontrol.Services;

/// <summary>
/// Persists scheduled-shutdown countdown and parent cancellation state.
/// Once the grace deadline has passed the schedule stays due until the machine actually
/// goes off: the client cannot observe its own shutdown succeeding, so a still-running
/// client must keep treating the schedule as unmet.
/// </summary>
public class ScheduledShutdownStateService
{
    private readonly string _stateFilePath;
    private readonly object _syncRoot = new();
    private readonly Func<TimeSpan> _uptimeProvider;
    private readonly Func<long> _logonSessionIdProvider;
    private ScheduledShutdownExecutionState _state;

    public ScheduledShutdownStateService(
        string? stateFilePath = null,
        Func<TimeSpan>? uptimeProvider = null,
        Func<long>? logonSessionIdProvider = null)
    {
        _stateFilePath = stateFilePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "ParentControl",
            "state",
            "scheduled-shutdown.json");
        _uptimeProvider = uptimeProvider
            ?? (() => TimeSpan.FromMilliseconds(Environment.TickCount64));
        _logonSessionIdProvider = logonSessionIdProvider ?? GetCurrentLogonSessionId;
        _state = LoadState();
    }

    public ScheduledShutdownEvaluation Evaluate(
        ScheduledShutdownTime schedule,
        DateTime now,
        int graceSeconds)
    {
        lock (_syncRoot)
        {
            if (!IsDueNow(schedule, now))
            {
                return ScheduledShutdownEvaluation.None;
            }

            EnsureTodayState(now);
            var record = FindRecord(schedule.Time);
            if (record?.CancelledAtUtc is not null)
            {
                return ScheduledShutdownEvaluation.None;
            }

            var nowUtc = now.ToUniversalTime();
            var currentBootStartedAtUtc = GetCurrentBootStartedAtUtc(now);
            var currentLogonSessionId = _logonSessionIdProvider();
            var grace = TimeSpan.FromSeconds(Math.Max(0, graceSeconds));

            if (record is null)
            {
                record = CreateRecord(schedule.Time, nowUtc, currentBootStartedAtUtc, currentLogonSessionId, grace);
                _state.Executions.Add(record);
                SaveState();
            }
            else if (IsDifferentBoot(record, currentBootStartedAtUtc))
            {
                // A Windows reboot receives a fresh grace period so a parent can react.
                ResetRecord(record, nowUtc, currentBootStartedAtUtc, currentLogonSessionId, grace);
                SaveState();
            }
            else if (record.DeadlineUtc == default)
            {
                // Compatibility with state files written by the previous version.
                record.DeadlineUtc = nowUtc.Add(grace);
                SaveState();
            }
            else if (record.DeadlineUtc <= nowUtc && record.LogonSessionId != currentLogonSessionId)
            {
                // The deadline passed in an earlier logon session, so the machine was switched
                // off or the user signed in again since then. That gets a fresh grace period;
                // a client restarted within the same logon session does not.
                ResetRecord(record, nowUtc, currentBootStartedAtUtc, currentLogonSessionId, grace);
                SaveState();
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

    /// <summary>
    /// Whether the schedule is enabled and its time has already passed on an applicable day.
    /// </summary>
    public static bool IsDueNow(ScheduledShutdownTime schedule, DateTime now)
    {
        if (!schedule.IsEnabled || !TimeOnly.TryParse(schedule.Time, out var scheduledTime))
        {
            return false;
        }

        var dayOfWeek = (int)now.DayOfWeek;
        if (schedule.DaysOfWeek.Count > 0 && !schedule.DaysOfWeek.Contains(dayOfWeek))
        {
            return false;
        }

        return now.Date.Add(scheduledTime.ToTimeSpan()) <= now;
    }

    /// <summary>
    /// 计划时间的统一形式（HH:mm），与状态记录的标识一致。
    /// </summary>
    public static string GetScheduleKey(string? scheduleTime) =>
        TimeOnly.TryParse(scheduleTime, out var time) ? time.ToString("HH:mm") : scheduleTime?.Trim() ?? string.Empty;

    /// <summary>
    /// Whether a parent already cancelled this schedule time on the day of <paramref name="now"/>.
    /// </summary>
    public bool IsCancelled(string? scheduleTime, DateTime now)
    {
        lock (_syncRoot)
        {
            var key = GetScheduleKey(scheduleTime);
            if (key.Length == 0)
            {
                return false;
            }

            EnsureTodayState(now);
            return FindRecord(key)?.CancelledAtUtc is not null;
        }
    }

    public void Cancel(ScheduledShutdownTime schedule, DateTime now)
    {
        lock (_syncRoot)
        {
            if (!TimeOnly.TryParse(schedule.Time, out _))
            {
                return;
            }

            EnsureTodayState(now);
            var nowUtc = now.ToUniversalTime();
            var record = FindRecord(schedule.Time) ?? CreateRecord(
                schedule.Time,
                nowUtc,
                GetCurrentBootStartedAtUtc(now),
                _logonSessionIdProvider(),
                TimeSpan.Zero);
            if (FindRecord(schedule.Time) is null)
            {
                _state.Executions.Add(record);
            }

            record.CancelledAtUtc = nowUtc;
            SaveState();
        }
    }

    private static ScheduledShutdownExecutionRecord CreateRecord(
        string scheduleTime,
        DateTime nowUtc,
        DateTime bootStartedAtUtc,
        long logonSessionId,
        TimeSpan grace) => new()
    {
        Time = GetScheduleKey(scheduleTime),
        TriggeredAtUtc = nowUtc,
        BootStartedAtUtc = bootStartedAtUtc,
        DeadlineUtc = nowUtc.Add(grace),
        LogonSessionId = logonSessionId
    };

    private static void ResetRecord(
        ScheduledShutdownExecutionRecord record,
        DateTime nowUtc,
        DateTime bootStartedAtUtc,
        long logonSessionId,
        TimeSpan grace)
    {
        record.TriggeredAtUtc = nowUtc;
        record.BootStartedAtUtc = bootStartedAtUtc;
        record.DeadlineUtc = nowUtc.Add(grace);
        record.LogonSessionId = logonSessionId;
    }

    private ScheduledShutdownExecutionRecord? FindRecord(string? scheduleTime)
    {
        var key = GetScheduleKey(scheduleTime);
        if (key.Length == 0)
        {
            return null;
        }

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

    #region 登录会话标识

    private const uint TOKEN_QUERY = 0x0008;
    private const int TokenStatistics = 10;

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;

        public readonly long Value => ((long)HighPart << 32) | LowPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_STATISTICS
    {
        public LUID TokenId;
        public LUID AuthenticationId;
        public long ExpirationTime;
        public uint TokenType;
        public uint ImpersonationLevel;
        public uint DynamicCharged;
        public uint DynamicAvailable;
        public uint GroupCount;
        public uint PrivilegeCount;
        public LUID ModifiedId;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(
        IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(
        IntPtr tokenHandle, int tokenInformationClass,
        out TOKEN_STATISTICS tokenInformation, int tokenInformationLength, out int returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    /// <summary>
    /// 当前登录会话的标识。同一次登录内启动的所有进程取值相同，重新登录后变化；
    /// 快速启动下的“关机再开机”同样会经过重新登录，所以也能识别。
    /// </summary>
    private static long GetCurrentLogonSessionId()
    {
        try
        {
            if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, out var tokenHandle))
            {
                return 0;
            }

            try
            {
                return GetTokenInformation(
                    tokenHandle, TokenStatistics, out var statistics,
                    Marshal.SizeOf<TOKEN_STATISTICS>(), out _)
                    ? statistics.AuthenticationId.Value
                    : 0;
            }
            finally
            {
                CloseHandle(tokenHandle);
            }
        }
        catch
        {
            return 0;
        }
    }

    #endregion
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
