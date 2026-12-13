using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

public class ScreenCaptureTests
{
    [Theory]
    [InlineData(1920, 1080, 1280, 1280, 720)]
    [InlineData(2560, 1440, 1280, 1280, 720)]
    [InlineData(1366, 768, 1280, 1280, 720)]
    [InlineData(1024, 768, 1280, 1024, 768)]
    [InlineData(1280, 720, 1280, 1280, 720)]
    [InlineData(100, 3000, 1280, 100, 3000)]
    public void FitWithin_Scales_Proportionally_And_Never_Upscales(
        int width, int height, int maxWidth, int expectedWidth, int expectedHeight)
    {
        Assert.Equal(
            (expectedWidth, expectedHeight),
            ScreenCapture.FitWithin(width, height, maxWidth));
    }

    [Fact]
    public void FitWithin_Rejects_Invalid_Input()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ScreenCapture.FitWithin(0, 100, 1280));
        Assert.Throws<ArgumentOutOfRangeException>(() => ScreenCapture.FitWithin(100, 0, 1280));
    }

    [Fact]
    public void ScreenFrame_And_CaptureScreen_Keep_Their_Wire_Numbers()
    {
        Assert.Equal(6, (int)ParentControl.Shared.Protocol.MessageType.ScreenFrame);
        Assert.Equal(6, (int)ParentControl.Shared.Protocol.RemoteActionType.CaptureScreen);
        Assert.Equal(5, (int)ParentControl.Shared.Protocol.RemoteActionType.LaunchApp);
    }

    [Fact]
    public void ScreenFrame_Skips_RequestId_When_It_Is_Not_Set()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(
            new ParentControl.Shared.Protocol.ScreenFrameMessage { ImageBase64 = "abc", Width = 4, Height = 3 });

        Assert.DoesNotContain("requestId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"ImageBase64\":\"abc\"", json);
    }
}
