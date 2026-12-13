using System.Text.Json;
using ParentControl.Shared.Protocol;
using Xunit;

namespace parentcontrol.Tests;

/// <summary>
/// 网页、服务端和电脑端按数值通信，新旧版本会同时在线，所以已有的数值不能变。
/// </summary>
public class ProtocolCompatibilityTests
{
    [Fact]
    public void Remote_Action_Numbers_Stay_Stable()
    {
        Assert.Equal(0, (int)RemoteActionType.LockScreen);
        Assert.Equal(1, (int)RemoteActionType.Shutdown);
        Assert.Equal(2, (int)RemoteActionType.UpdateConfig);
        Assert.Equal(3, (int)RemoteActionType.QueryUsageHistory);
        Assert.Equal(4, (int)RemoteActionType.None);
        Assert.Equal(5, (int)RemoteActionType.LaunchApp);
        Assert.Equal(6, (int)RemoteActionType.CaptureScreen);
        Assert.Equal(7, (int)RemoteActionType.Restart);
    }

    [Fact]
    public void Response_Carries_RequestId_Through_The_Wire()
    {
        // 电脑端按小驼峰发送，服务端和网页接收时都不区分大小写。
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };
        var withoutRequestId = JsonSerializer.Serialize(new ResponseMessage { Message = "ok" }, options);
        var withRequestId = JsonSerializer.Serialize(
            new ResponseMessage { Message = "ok", RequestId = "abc" },
            options);

        Assert.DoesNotContain("requestId", withoutRequestId, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"requestId\":\"abc\"", withRequestId);
        Assert.Equal("abc", JsonSerializer.Deserialize<ResponseMessage>(withRequestId, options)!.RequestId);
        Assert.Null(JsonSerializer.Deserialize<ResponseMessage>(withoutRequestId, options)!.RequestId);
    }
}
