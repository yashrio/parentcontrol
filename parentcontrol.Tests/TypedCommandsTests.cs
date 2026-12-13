using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

public class TypedCommandsTests
{
    [Theory]
    [InlineData("resetLockState")]
    [InlineData("checkUpdate")]
    [InlineData("changePassword")]
    [InlineData("startScreenView")]
    [InlineData("stopScreenView")]
    [InlineData("activateScenario")]
    [InlineData("addScenario")]
    [InlineData("updateScenario")]
    [InlineData("deleteScenario")]
    public void Every_Typed_Command_The_Web_Can_Send_Is_Registered(string configType)
    {
        Assert.Contains(TypedCommands.Known, command => command == configType);
        Assert.True(TypedCommands.IsKnown(configType));
    }

    [Theory]
    // 新版网页对旧版电脑端下发的指令、拼错的类型、空值：都不能被当成已知指令
    [InlineData("startScreenView2")]
    [InlineData("ResetLockState")]
    [InlineData("activateScenarios")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_Else_Is_Not_A_Known_Typed_Command(string? configType)
    {
        Assert.False(TypedCommands.IsKnown(configType));
    }

    [Fact]
    public void Known_Commands_Are_Unique()
    {
        Assert.Equal(TypedCommands.Known.Length, TypedCommands.Known.Distinct().Count());
    }
}
