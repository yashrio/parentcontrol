using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

/// <summary>
/// 这些测试只使用假的关机函数，不会真的关机。
/// </summary>
public class ShutdownSupervisorTests
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(10);

    [Fact]
    public void Shutdown_In_Progress_Is_Retried_Until_The_Demand_Is_Released()
    {
        // 模拟：系统正在等待用户处理“应用阻止关机”界面，所有尝试都返回“关机正在进行中”。
        using var supervisor = CreateSupervisor(() => ShutdownAttemptResult.Failed(
            "ExitWindowsEx", ShutdownAttemptResult.ErrorShutdownInProgress, "1115"));
        var attempts = Track(supervisor);

        supervisor.Demand("scheduled:22:30", "定时关机 22:30");

        Assert.True(attempts.WaitForCount(3, TimeSpan.FromSeconds(5)), $"只尝试了 {attempts.Count} 次");

        supervisor.Release("scheduled:22:30");
        var countAtRelease = attempts.Count;
        Thread.Sleep(200);

        Assert.Equal(countAtRelease, attempts.Count);
        Assert.Equal(0, supervisor.ActiveDemandCount);
    }

    [Fact]
    public void Accepted_Request_Is_Rechecked_Because_Accepted_Is_Not_Shut_Down()
    {
        using var supervisor = CreateSupervisor(() => ShutdownAttemptResult.AcceptedBy("ExitWindowsEx"));
        var attempts = Track(supervisor);

        supervisor.Demand("remote", "家长远程关机");

        Assert.True(attempts.WaitForCount(3, TimeSpan.FromSeconds(5)), $"只尝试了 {attempts.Count} 次");
    }

    [Fact]
    public void Demand_Stops_Once_Its_Rule_No_Longer_Requires_Shutdown()
    {
        // 家长提高了时长限制：规则不再要求关机，重试必须立刻停止。
        var checks = 0;
        using var supervisor = CreateSupervisor(() => ShutdownAttemptResult.Failed("ExitWindowsEx", 1115, "1115"));
        var attempts = Track(supervisor);

        supervisor.Demand("dailyLimit", "每日使用时长已达上限", () => ++checks <= 2);

        Assert.True(attempts.WaitForCount(2, TimeSpan.FromSeconds(5)), $"只尝试了 {attempts.Count} 次");
        Assert.True(WaitUntil(() => supervisor.ActiveDemandCount == 0, TimeSpan.FromSeconds(5)), "作废的关机要求未被移除");

        var countAfterRuleChange = attempts.Count;
        Thread.Sleep(200);
        Assert.Equal(countAfterRuleChange, attempts.Count);
    }

    [Fact]
    public void Unreadable_Rule_Keeps_The_Demand()
    {
        using var supervisor = CreateSupervisor(() => ShutdownAttemptResult.Failed("ExitWindowsEx", 1115, "1115"));
        var attempts = Track(supervisor);

        supervisor.Demand("dailyLimit", "每日使用时长已达上限", () => throw new InvalidOperationException("busy"));

        Assert.True(attempts.WaitForCount(2, TimeSpan.FromSeconds(5)), $"只尝试了 {attempts.Count} 次");
        Assert.Equal(1, supervisor.ActiveDemandCount);
    }

    [Fact]
    public void Throwing_Shutdown_Call_Is_Retried()
    {
        using var supervisor = CreateSupervisor(() => throw new InvalidOperationException("boom"));
        var attempts = Track(supervisor);

        supervisor.Demand("remote", "家长远程关机");

        Assert.True(attempts.WaitForCount(3, TimeSpan.FromSeconds(5)), $"只尝试了 {attempts.Count} 次");
    }

    [Fact]
    public void Demanding_The_Same_Key_Twice_Keeps_A_Single_Demand()
    {
        using var supervisor = CreateSupervisor(() => ShutdownAttemptResult.Failed("ExitWindowsEx", 1115, "1115"));

        supervisor.Demand("scheduled:22:30", "定时关机 22:30");
        supervisor.Demand("scheduled:22:30", "定时关机 22:30");

        Assert.Equal(1, supervisor.ActiveDemandCount);
        Assert.True(supervisor.HasDemand("SCHEDULED:22:30"));
    }

    [Fact]
    public void Released_Demand_Can_Be_Demanded_Again()
    {
        using var supervisor = CreateSupervisor(() => ShutdownAttemptResult.Failed("ExitWindowsEx", 1115, "1115"));
        var attempts = Track(supervisor);

        supervisor.Demand("remote", "家长远程关机");
        Assert.True(attempts.WaitForCount(1, TimeSpan.FromSeconds(5)));
        supervisor.Release("remote");
        Assert.False(supervisor.HasDemand("remote"));

        supervisor.Demand("remote", "家长远程关机");

        Assert.True(attempts.WaitForCount(2, TimeSpan.FromSeconds(5)), $"只尝试了 {attempts.Count} 次");
    }

    private static ShutdownSupervisor CreateSupervisor(Func<ShutdownAttemptResult> attempt) =>
        new(attempt, RetryInterval, _ => { });

    private static AttemptTracker Track(ShutdownSupervisor supervisor)
    {
        var tracker = new AttemptTracker();
        supervisor.Attempted += tracker.OnAttempted;
        return tracker;
    }

    private static bool WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                return false;
            }

            Thread.Sleep(5);
        }

        return true;
    }

    private sealed class AttemptTracker
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public void OnAttempted(object? sender, ShutdownAttemptEventArgs e) => Interlocked.Increment(ref _count);

        public bool WaitForCount(int count, TimeSpan timeout) =>
            WaitUntil(() => Count >= count, timeout);
    }
}
