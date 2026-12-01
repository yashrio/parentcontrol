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
    public void Executed_Schedule_Does_Not_Execute_Again_In_Same_Boot()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        var uptime = TimeSpan.FromHours(1);
        var service = CreateService(() => uptime);
        service.MarkExecuted(schedule, now);

        uptime += TimeSpan.FromSeconds(1);
        var evaluation = service.Evaluate(schedule, now.AddSeconds(1), 60);

        Assert.Equal(ScheduledShutdownDecision.None, evaluation.Decision);
    }

    [Fact]
    public void Windows_Reboot_Gets_A_Fresh_Grace_Period()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        var firstBoot = CreateService(() => TimeSpan.FromHours(1));
        firstBoot.MarkExecuted(schedule, now);

        var rebootedMachine = CreateService(() => TimeSpan.FromHours(2));
        var evaluation = rebootedMachine.Evaluate(schedule, now.AddMinutes(5), 60);

        Assert.Equal(ScheduledShutdownDecision.StartCountdown, evaluation.Decision);
        Assert.InRange(evaluation.RemainingSeconds, 59, 60);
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
    public void Non_Applicable_Day_Does_Not_Execute()
    {
        var now = DateTime.Now;
        var schedule = CreateSchedule(now.AddMinutes(-1));
        schedule.DaysOfWeek = new List<int> { ((int)now.DayOfWeek + 1) % 7 };
        var service = CreateService(() => TimeSpan.FromHours(1));

        var evaluation = service.Evaluate(schedule, now, 60);

        Assert.Equal(ScheduledShutdownDecision.None, evaluation.Decision);
    }

    private ScheduledShutdownStateService CreateService(Func<TimeSpan> uptimeProvider) =>
        new(_stateFilePath, uptimeProvider);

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
