using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

/// <summary>
/// 这些测试用假的截图函数，不会真的截取屏幕。
/// </summary>
public class ScreenViewServiceTests
{
    private readonly List<DateTime> _clock = new() { new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc) };
    private int _captureCount;

    private ScreenViewService CreateService() => new(
        () =>
        {
            _captureCount++;
            return new ScreenImage([0xFF, 0xD8, 0xFF], 1280, 720);
        },
        () => _clock[0]);

    private void Advance(TimeSpan elapsed) => _clock[0] = _clock[0].Add(elapsed);

    [Fact]
    public void Unauthorized_Or_Empty_Requester_Never_Gets_A_Frame()
    {
        var service = CreateService();

        Assert.Equal(ScreenCaptureStatus.NotAuthorized, service.TryCapture("web-1").Status);
        Assert.Equal(ScreenCaptureStatus.NotAuthorized, service.TryCapture(null).Status);
        Assert.Equal(ScreenCaptureStatus.NotAuthorized, service.TryCapture("  ").Status);
        Assert.False(service.Authorize(null));
        Assert.False(service.Authorize(""));
        Assert.Equal(0, _captureCount);
    }

    [Fact]
    public void Authorization_Is_For_Its_Own_Requester_Only()
    {
        var service = CreateService();
        service.Authorize("web-1");

        var outcome = service.TryCapture("WEB-1");

        Assert.Equal(ScreenCaptureStatus.Captured, outcome.Status);
        Assert.NotNull(outcome.Image);
        Assert.Equal(ScreenCaptureStatus.NotAuthorized, service.TryCapture("web-2").Status);
        Assert.Equal(1, _captureCount);
    }

    [Fact]
    public void Revoked_Requester_Cannot_Capture_Again_Until_Reauthorized()
    {
        var service = CreateService();
        service.Authorize("web-1");
        service.Revoke("web-1");
        Assert.Equal(ScreenCaptureStatus.NotAuthorized, service.TryCapture("web-1").Status);

        service.Authorize("web-1");
        Assert.Equal(ScreenCaptureStatus.Captured, service.TryCapture("web-1").Status);
    }

    [Fact]
    public void Authorization_Expires_After_Idle_Timeout_And_Keeps_Alive_While_Used()
    {
        var service = CreateService();
        service.Authorize("web-1");
        service.TryCapture("web-1");

        // 一直在看：每次请求都会刷新有效期
        for (var round = 0; round < 5; round++)
        {
            Advance(TimeSpan.FromSeconds(90));
            Assert.Equal(ScreenCaptureStatus.Captured, service.TryCapture("web-1").Status);
        }

        // 闲置恰好到时限时仍有效，越过时限才失效
        Advance(ScreenViewService.IdleTimeout);
        Assert.True(service.IsAuthorized("web-1"));
        Advance(TimeSpan.FromSeconds(1));
        Assert.False(service.IsAuthorized("web-1"));
        Assert.Equal(ScreenCaptureStatus.NotAuthorized, service.TryCapture("web-1").Status);
    }

    [Fact]
    public void Capture_Is_Limited_To_One_Per_Second()
    {
        var service = CreateService();
        service.Authorize("web-1");

        Assert.Equal(ScreenCaptureStatus.Captured, service.TryCapture("web-1").Status);
        Advance(TimeSpan.FromMilliseconds(400));
        Assert.Equal(ScreenCaptureStatus.TooFrequent, service.TryCapture("web-1").Status);
        Advance(TimeSpan.FromMilliseconds(700));
        Assert.Equal(ScreenCaptureStatus.Captured, service.TryCapture("web-1").Status);
        Assert.Equal(2, _captureCount);
    }

    [Fact]
    public void Capture_Failure_Propagates_To_The_Caller()
    {
        var service = new ScreenViewService(
            () => throw new InvalidOperationException("no desktop"),
            () => _clock[0]);
        service.Authorize("web-1");

        Assert.Throws<InvalidOperationException>(() => service.TryCapture("web-1"));
    }
}
