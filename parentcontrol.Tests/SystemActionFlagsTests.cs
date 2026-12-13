using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

/// <summary>
/// 这些测试只读取参数，不会真的关机或重启。
/// 参数里的数值是 Windows 文档里规定的标志位：强制标志决定系统是否因为应用阻止而停下来等确认。
/// </summary>
public class SystemActionFlagsTests
{
    // ExitWindowsEx
    private const uint EwxShutdown = 0x0001;
    private const uint EwxReboot = 0x0002;
    private const uint EwxForce = 0x0004;
    private const uint EwxPoweroff = 0x0008;

    // InitiateShutdown
    private const uint ShutdownForceOthers = 0x0001;
    private const uint ShutdownForceSelf = 0x0002;
    private const uint ShutdownRestart = 0x0004;
    private const uint ShutdownPoweroff = 0x0008;

    [Fact]
    public void Restart_Uses_Reboot_Flags_And_Always_Forces()
    {
        var action = SystemActionService.RestartAction;

        Assert.Equal(EwxReboot | EwxForce, action.ExitWindowsFlags);
        Assert.Equal(
            ShutdownRestart | ShutdownForceOthers | ShutdownForceSelf,
            action.InitiateShutdownFlags);
        Assert.Equal("/r /t 0 /f", action.ShutdownExeArguments);
    }

    [Fact]
    public void Restart_Parameters_Never_Contain_Shutdown_Or_Poweroff()
    {
        var action = SystemActionService.RestartAction;

        Assert.Equal(0u, action.ExitWindowsFlags & (EwxShutdown | EwxPoweroff));
        Assert.Equal(0u, action.InitiateShutdownFlags & ShutdownPoweroff);
        Assert.DoesNotContain("/s", action.ShutdownExeArguments);
    }

    [Fact]
    public void Shutdown_Parameters_Are_Unchanged()
    {
        var action = SystemActionService.ShutdownAction;

        Assert.Equal(EwxShutdown | EwxForce | EwxPoweroff, action.ExitWindowsFlags);
        Assert.Equal(
            ShutdownPoweroff | ShutdownForceOthers | ShutdownForceSelf,
            action.InitiateShutdownFlags);
        Assert.Equal("/s /t 0 /f", action.ShutdownExeArguments);
    }

    [Fact]
    public void Both_Actions_Carry_The_Force_Flag_In_All_Three_Layers()
    {
        foreach (var action in new[] { SystemActionService.ShutdownAction, SystemActionService.RestartAction })
        {
            Assert.NotEqual(0u, action.ExitWindowsFlags & EwxForce);
            Assert.NotEqual(0u, action.InitiateShutdownFlags & ShutdownForceOthers);
            Assert.NotEqual(0u, action.InitiateShutdownFlags & ShutdownForceSelf);
            Assert.Contains("/f", action.ShutdownExeArguments);
            Assert.Contains("/t 0", action.ShutdownExeArguments);
        }
    }

    [Fact]
    public void Shutdown_Reason_Is_Marked_As_Planned()
    {
        // SHTDN_REASON_FLAG_PLANNED；传 0 会被当成计划外关机
        Assert.Equal(0x80000000u, SystemActionService.PlannedShutdownReason);
    }
}
