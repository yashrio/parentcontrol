namespace parentcontrol.Services;

/// <summary>
/// Pure helpers used by both daily and per-application usage accounting.
/// </summary>
public static class UsageMath
{
    /// <summary>
    /// Converts a wall-clock segment to an interactively used segment. Once input has been idle
    /// longer than the threshold, only the threshold period following the last input is kept.
    /// </summary>
    public static (DateTime ActiveEndUtc, TimeSpan ActiveDuration) GetActiveInterval(
        DateTime segmentStartUtc,
        DateTime nowUtc,
        TimeSpan idle,
        TimeSpan idleThreshold)
    {
        if (nowUtc <= segmentStartUtc)
        {
            return (segmentStartUtc, TimeSpan.Zero);
        }

        var activeEndUtc = nowUtc;
        if (idleThreshold > TimeSpan.Zero && idle > idleThreshold)
        {
            var lastInputUtc = nowUtc - idle;
            activeEndUtc = lastInputUtc + idleThreshold;
        }

        if (activeEndUtc < segmentStartUtc)
        {
            return (segmentStartUtc, TimeSpan.Zero);
        }
        if (activeEndUtc > nowUtc)
        {
            activeEndUtc = nowUtc;
        }

        return (activeEndUtc, activeEndUtc - segmentStartUtc);
    }

    /// <summary>
    /// Calculates idle duration from 32-bit Windows tick counts, safely handling the 49.7-day wraparound.
    /// </summary>
    public static TimeSpan GetIdleTimeFromTickCounts(uint currentTickCount, uint lastInputTickCount)
    {
        var idleMilliseconds = unchecked(currentTickCount - lastInputTickCount);
        return TimeSpan.FromMilliseconds(idleMilliseconds);
    }

    public static string GetUsageKey(string processName, string? executablePath)
    {
        if (!string.IsNullOrWhiteSpace(executablePath))
        {
            return executablePath.Trim().ToUpperInvariant();
        }

        return processName.Trim().ToUpperInvariant();
    }
}
