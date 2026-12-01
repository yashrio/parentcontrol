using parentcontrol.Models;
using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

public class SettingsNormalizerTests
{
    [Fact]
    public void NormalizeProcessName_Strips_Exe_Suffix_Case_Insensitively()
    {
        Assert.Equal("notepad", SettingsNormalizer.NormalizeProcessName(" notepad.EXE "));
        Assert.Equal("Weixin", SettingsNormalizer.NormalizeProcessName("Weixin.exe"));
        Assert.Equal("game", SettingsNormalizer.NormalizeProcessName("game.exe.EXE"));
        Assert.Equal(string.Empty, SettingsNormalizer.NormalizeProcessName("   "));
    }

    [Fact]
    public void NormalizeSettings_Clamps_Out_Of_Range_Values_To_Safe_Bounds()
    {
        var settings = new AppSettings
        {
            MaxDailyMinutes = 0,
            MonitorIntervalSeconds = 999,
            TimeLimitWarningSeconds = 3600,
            TimeLimitActionDelaySeconds = -5,
            IdleTimeoutSeconds = 99999,
            ScheduledShutdownGraceSeconds = 1000,
            UpdateCheckIntervalMinutes = 0,
            UpdateChannel = "BETA",
            BlockedApps = new List<BlockedApp>
            {
                new() { Name = " ", ProcessName = "Weixin.exe", ExecutablePath = "  " }
            }
        };

        SettingsNormalizer.NormalizeSettings(settings);

        Assert.Equal(1, settings.MaxDailyMinutes);
        Assert.Equal(60, settings.MonitorIntervalSeconds);
        Assert.Equal(600, settings.TimeLimitWarningSeconds);
        Assert.Equal(0, settings.TimeLimitActionDelaySeconds);
        Assert.Equal(3600, settings.IdleTimeoutSeconds);
        Assert.Equal(300, settings.ScheduledShutdownGraceSeconds);
        Assert.Equal(1, settings.UpdateCheckIntervalMinutes);
        Assert.Equal("beta", settings.UpdateChannel);
        Assert.Equal("Weixin", settings.BlockedApps[0].ProcessName);
        Assert.Equal("Weixin", settings.BlockedApps[0].Name);
        Assert.Null(settings.BlockedApps[0].ExecutablePath);
    }

    [Fact]
    public void NormalizeScenario_Preserves_Zero_Delay_And_Normalizes_BlockTimeSlots()
    {
        var scenario = new ScenarioTemplate
        {
            Name = "  学习模式  ",
            MaxDailyMinutes = 5000,
            TimeLimitWarningSeconds = 0,
            TimeLimitActionDelaySeconds = 0,
            BlockedApps = new List<BlockedAppInScenario>
            {
                new()
                {
                    Name = "游戏",
                    ProcessName = "Arknights.exe",
                    EnableBlockTimeSlots = true,
                    BlockTimeSlots = new List<TimeSlot>
                    {
                        new()
                        {
                            StartTime = new TimeOnly(8, 0),
                            EndTime = new TimeOnly(20, 0),
                            DaysOfWeek = new List<int> { 5, 1, 1, 9, -1 }
                        }
                    }
                }
            }
        };

        SettingsNormalizer.NormalizeScenario(scenario);

        Assert.Equal("学习模式", scenario.Name);
        Assert.Equal(1440, scenario.MaxDailyMinutes);
        Assert.Equal(0, scenario.TimeLimitWarningSeconds);
        Assert.Equal(0, scenario.TimeLimitActionDelaySeconds);
        Assert.Equal("Arknights", scenario.BlockedApps[0].ProcessName);
        Assert.Equal(new[] { 1, 5 }, scenario.BlockedApps[0].BlockTimeSlots[0].DaysOfWeek);
    }
}
