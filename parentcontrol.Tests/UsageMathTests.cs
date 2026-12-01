using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

public class UsageMathTests
{
    [Fact]
    public void ActiveInterval_Keeps_Only_Threshold_After_Last_Input()
    {
        var start = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Utc);
        var now = start.AddMinutes(5);

        var (activeEnd, duration) = UsageMath.GetActiveInterval(
            start, now, TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(1));

        Assert.Equal(start.AddMinutes(2), activeEnd);
        Assert.Equal(TimeSpan.FromMinutes(2), duration);
    }

    [Fact]
    public void ActiveInterval_Excludes_Entire_Segment_When_Input_Predates_Segment()
    {
        var start = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Utc);
        var now = start.AddMinutes(5);

        var (activeEnd, duration) = UsageMath.GetActiveInterval(
            start, now, TimeSpan.FromMinutes(6), TimeSpan.FromMinutes(1));

        Assert.Equal(start, activeEnd);
        Assert.Equal(TimeSpan.Zero, duration);
    }

    [Fact]
    public void Consecutive_Intervals_Do_Not_Double_Count_Wall_Clock()
    {
        var start = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Utc);
        var firstEnd = start.AddSeconds(1.25);
        var secondEnd = firstEnd.AddSeconds(1.25);

        var first = UsageMath.GetActiveInterval(start, firstEnd, TimeSpan.Zero, TimeSpan.FromMinutes(5)).ActiveDuration;
        var second = UsageMath.GetActiveInterval(firstEnd, secondEnd, TimeSpan.Zero, TimeSpan.FromMinutes(5)).ActiveDuration;

        Assert.Equal(TimeSpan.FromSeconds(2.5), first + second);
    }

    [Fact]
    public void UsageKey_Prefers_Executable_Path()
    {
        var first = UsageMath.GetUsageKey("app", @"C:\Apps\App.EXE");
        var second = UsageMath.GetUsageKey("different-name", @"c:\apps\app.exe");

        Assert.Equal(first, second);
    }

    [Fact]
    public void IdleTime_Handles_32Bit_TickCount_Wraparound()
    {
        uint lastInput = uint.MaxValue - 1000;
        uint current = 500;

        var idle = UsageMath.GetIdleTimeFromTickCounts(current, lastInput);

        Assert.Equal(TimeSpan.FromMilliseconds(1501), idle);
    }

    [Fact]
    public void IdleTime_Computes_Normal_Elapsed_Duration()
    {
        var idle = UsageMath.GetIdleTimeFromTickCounts(25_000, 10_000);

        Assert.Equal(TimeSpan.FromSeconds(15), idle);
    }

    [Fact]
    public void ActiveInterval_Keeps_Full_Segment_When_Idle_Detection_Is_Disabled()
    {
        var start = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Utc);
        var now = start.AddMinutes(5);

        var (activeEnd, duration) = UsageMath.GetActiveInterval(
            start, now, TimeSpan.FromMinutes(10), TimeSpan.Zero);

        Assert.Equal(now, activeEnd);
        Assert.Equal(TimeSpan.FromMinutes(5), duration);
    }
}
