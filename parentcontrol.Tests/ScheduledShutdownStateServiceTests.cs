using System.Text.Json;
using parentcontrol.Models;
using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

public class ScheduledShutdownStateServiceTests : IDisposable
{
    private readonly string _stateFilePath;

    public ScheduledShutdownStateServiceTests()
    {
        _stateFilePath = Path.Combine(
            Path.GetTempPath(),
            $"parentcontrol-scheduled-shutdown-{Guid.NewGuid():N}.json");
    }

    [Fact]
    public void Past_Time_Starts_Countdown_When_Not_Recorded()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        var service = CreateService(() => TimeSpan.FromHours(1));

        var evaluation = service.Evaluate(schedule, now, 60);

        Assert.Equal(ScheduledShutdownDecision.StartCountdown, evaluation.Decision);
        Assert.InRange(evaluation.RemainingSeconds, 59, 60);
    }

    [Fact]
    public void Client_Restart_Does_Not_Reset_Countdown()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        var uptime = TimeSpan.FromHours(1);
        var firstService = CreateService(() => uptime);
        firstService.Evaluate(schedule, now, 60);

        uptime += TimeSpan.FromSeconds(20);
        var restartedService = CreateService(() => uptime);
        var evaluation = restartedService.Evaluate(schedule, now.AddSeconds(20), 60);

        Assert.Equal(ScheduledShutdownDecision.StartCountdown, evaluation.Decision);
        Assert.InRange(evaluation.RemainingSeconds, 39, 41);
    }

    [Fact]
    public void Execute_Decision_Is_Returned_After_Deadline()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        var uptime = TimeSpan.FromHours(1);
        var service = CreateService(() => uptime);
        service.Evaluate(schedule, now, 60);

        uptime += TimeSpan.FromSeconds(61);
        var evaluation = service.Evaluate(schedule, now.AddSeconds(61), 60);

        Assert.Equal(ScheduledShutdownDecision.Execute, evaluation.Decision);
        Assert.Equal(0, evaluation.RemainingSeconds);
    }

    [Fact]
    public void Parent_Cancellation_Persists_Across_Client_And_Windows_Restart()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        var service = CreateService(() => TimeSpan.FromHours(1));
        service.Evaluate(schedule, now, 60);
        service.Cancel(schedule, now);

        var rebootedMachine = CreateService(() => TimeSpan.FromHours(2));
        var evaluation = rebootedMachine.Evaluate(schedule, now.AddMinutes(5), 60);

        Assert.Equal(ScheduledShutdownDecision.None, evaluation.Decision);
    }

    [Fact]
    public void Unmet_Deadline_Keeps_Execute_After_Client_Restart_In_Same_Logon_Session()
    {
        // 关机失败后客户端被重新拉起：电脑没有关过机，同一次登录里必须继续关机。
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        var uptime = TimeSpan.FromHours(1);
        CreateService(() => uptime).Evaluate(schedule, now, 60);

        uptime += TimeSpan.FromSeconds(61);
        var evaluation = CreateService(() => uptime).Evaluate(schedule, now.AddSeconds(61), 60);
        var afterRestart = CreateService(() => uptime).Evaluate(schedule, now.AddSeconds(62), 60);

        Assert.Equal(ScheduledShutdownDecision.Execute, evaluation.Decision);
        Assert.Equal(ScheduledShutdownDecision.Execute, afterRestart.Decision);
    }

    [Fact]
    public void Windows_Reboot_Gets_A_Fresh_Grace_Period()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        CreateService(() => TimeSpan.FromHours(1)).Evaluate(schedule, now, 60);

        var rebootedMachine = CreateService(() => TimeSpan.FromHours(2));
        var evaluation = rebootedMachine.Evaluate(schedule, now.AddMinutes(5), 60);

        Assert.Equal(ScheduledShutdownDecision.StartCountdown, evaluation.Decision);
        Assert.InRange(evaluation.RemainingSeconds, 59, 60);
    }

    [Fact]
    public void New_Logon_Session_After_Deadline_Gets_A_Fresh_Grace_Period()
    {
        // 快速启动下“关机再开机”开机时长不变，但会重新登录：家长仍有时间用密码取消。
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        var uptime = TimeSpan.FromHours(1);
        CreateService(() => uptime, logonSessionId: 1).Evaluate(schedule, now, 60);

        uptime += TimeSpan.FromSeconds(61);
        var evaluation = CreateService(() => uptime, logonSessionId: 2)
            .Evaluate(schedule, now.AddSeconds(61), 60);

        Assert.Equal(ScheduledShutdownDecision.StartCountdown, evaluation.Decision);
        Assert.InRange(evaluation.RemainingSeconds, 59, 60);
    }

    [Fact]
    public void Countdown_In_Progress_Is_Not_Reset_By_New_Logon_Session()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        var uptime = TimeSpan.FromHours(1);
        CreateService(() => uptime, logonSessionId: 1).Evaluate(schedule, now, 60);

        uptime += TimeSpan.FromSeconds(20);
        var evaluation = CreateService(() => uptime, logonSessionId: 2)
            .Evaluate(schedule, now.AddSeconds(20), 60);

        Assert.Equal(ScheduledShutdownDecision.StartCountdown, evaluation.Decision);
        Assert.InRange(evaluation.RemainingSeconds, 39, 41);
    }

    [Fact]
    public void IsCancelled_Reports_Parent_Cancellation_For_That_Time_Only()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        var otherTime = schedule.Time == "00:00" ? "00:01" : "00:00";
        var service = CreateService(() => TimeSpan.FromHours(1));
        service.Cancel(schedule, now);

        Assert.True(service.IsCancelled(schedule.Time, now));
        Assert.False(service.IsCancelled(otherTime, now));
    }

    [Fact]
    public void IsDueNow_Requires_Enabled_Schedule_And_Passed_Time()
    {
        var now = new DateTime(2026, 11, 21, 22, 30, 0);
        var schedule = new ScheduledShutdownTime
        {
            Time = "22:30",
            DaysOfWeek = new List<int> { (int)now.DayOfWeek }
        };

        Assert.True(ScheduledShutdownStateService.IsDueNow(schedule, now));
        Assert.False(ScheduledShutdownStateService.IsDueNow(schedule, now.AddSeconds(-1)));
        Assert.False(ScheduledShutdownStateService.IsDueNow(schedule, now.AddDays(1)));

        schedule.IsEnabled = false;
        Assert.False(ScheduledShutdownStateService.IsDueNow(schedule, now));
    }

    [Fact]
    public void Default_Provider_Records_A_Stable_Logon_Session_Id()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        new ScheduledShutdownStateService(_stateFilePath).Evaluate(schedule, now, 60);
        var first = ReadSingleRecord();

        new ScheduledShutdownStateService(_stateFilePath).Evaluate(schedule, now, 60);
        var second = ReadSingleRecord();

        Assert.NotEqual(0, first.LogonSessionId);
        Assert.Equal(first.LogonSessionId, second.LogonSessionId);
    }

    [Fact]
    public void Non_Applicable_Day_Does_Not_Execute()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        schedule.DaysOfWeek = new List<int> { ((int)now.DayOfWeek + 1) % 7 };
        var service = CreateService(() => TimeSpan.FromHours(1));

        var evaluation = service.Evaluate(schedule, now, 60);

        Assert.Equal(ScheduledShutdownDecision.None, evaluation.Decision);
    }

    private ScheduledShutdownExecutionRecord ReadSingleRecord()
    {
        var state = JsonSerializer.Deserialize<ScheduledShutdownExecutionState>(
            File.ReadAllText(_stateFilePath));
        return Assert.Single(state!.Executions);
    }

    private ScheduledShutdownStateService CreateService(
        Func<TimeSpan> uptimeProvider,
        long logonSessionId = 1) =>
        new(_stateFilePath, uptimeProvider, () => logonSessionId);

    private static ScheduledShutdownTime CreateSchedule(DateTime time) =>
        new()
        {
            Time = time.ToString("HH:mm"),
            DaysOfWeek = new List<int> { 0, 1, 2, 3, 4, 5, 6 }
        };

    public void Dispose()
    {
        if (File.Exists(_stateFilePath))
        {
            File.Delete(_stateFilePath);
        }
    }
}
