using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using ParentControl.Client.Client.Services;
using ParentControl.Shared.Protocol;
using Xunit;
// 宿主工程带 WinForms，那里也有一个 Message；这里指明用的是协议里的 Message
using Message = ParentControl.Shared.Protocol.Message;

namespace parentcontrol.Tests;

/// <summary>
/// 截屏回传的回归：2026-12-12 电脑端把画面消息发出去时漏了消息类型（Type），
/// 服务端把它当成心跳丢掉了，网页端只能一直等到超时。这两条测试钉住“发出去的消息必须带类型、必须回给请求方”。
/// 通过反射调用私有的 HandleCommandAsync，不需要真的连服务器。
/// </summary>
public class CommandHandlerReplyTests
{
    /// <summary>只记录发出去的消息，不连服务器。</summary>
    private class RecordingClient : RemoteControlClient
    {
        public List<Message> Sent { get; } = new();

        public RecordingClient() : base("http://localhost", "BOOKROOM-PC", "BOOKROOM-PC", NullLogger<RemoteControlClient>.Instance)
        {
        }

        public override Task SendMessageAsync(Message message)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private static CommandMessage CaptureCommand(string requester = "web-1", string requestId = "req-1") => new()
    {
        Type = MessageType.Command,
        DeviceId = "BOOKROOM-PC",
        Action = RemoteActionType.CaptureScreen,
        Data = new { requesterDeviceId = requester, requestId },
    };

    private static async Task<List<Message>> RunAsync(RecordingClient client, CommandHandler handler, CommandMessage command)
    {
        var method = typeof(CommandHandler).GetMethod("HandleCommandAsync", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("HandleCommandAsync not found");
        await (Task)method.Invoke(handler, new object[] { command })!;
        return client.Sent;
    }

    [Fact]
    public async Task Screen_Frame_Is_Sent_As_ScreenFrame_And_Addressed_To_The_Requester()
    {
        var client = new RecordingClient();
        // 故意不带 Type：宿主（RemoteControlService）构造画面消息的地方现在带了类型，
        // 这条测试保证就算哪天又漏了，发送处也会补上。
        var handler = new CommandHandler(
            client, null, null, null, null,
            NullLogger<CommandHandler>.Instance,
            captureScreen: _ => new ScreenFrameMessage
            {
                ImageBase64 = "ZmFrZQ==",
                Width = 1280,
                Height = 720,
                CapturedAtUtc = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc),
            });

        await RunAsync(client, handler, CaptureCommand());

        var frame = Assert.IsType<ScreenFrameMessage>(Assert.Single(client.Sent));
        Assert.Equal(MessageType.ScreenFrame, frame.Type);
        Assert.Equal("web-1", frame.DeviceId);
        Assert.Equal("req-1", frame.RequestId);
        Assert.Equal("ZmFrZQ==", frame.ImageBase64);
    }

    [Fact]
    public async Task Screen_View_Refusal_Is_Sent_As_A_Response_To_The_Requester()
    {
        var client = new RecordingClient();
        var handler = new CommandHandler(
            client, null, null, null, null,
            NullLogger<CommandHandler>.Instance,
            captureScreen: _ => new ResponseMessage { Success = false, Message = "电脑当前处于锁屏状态，无法查看屏幕" });

        await RunAsync(client, handler, CaptureCommand());

        var refusal = Assert.IsType<ResponseMessage>(Assert.Single(client.Sent));
        Assert.Equal(MessageType.Response, refusal.Type);
        Assert.False(refusal.Success);
        Assert.Equal("web-1", refusal.DeviceId);
        Assert.Equal("req-1", refusal.RequestId);
    }

    [Fact]
    public async Task Missing_Capture_Host_Still_Replies_A_Typed_Response()
    {
        var client = new RecordingClient();
        var handler = new CommandHandler(
            client, null, null, null, null,
            NullLogger<CommandHandler>.Instance);

        await RunAsync(client, handler, CaptureCommand());

        var refusal = Assert.IsType<ResponseMessage>(Assert.Single(client.Sent));
        Assert.Equal(MessageType.Response, refusal.Type);
        Assert.False(refusal.Success);
        Assert.Equal("web-1", refusal.DeviceId);
    }

    [Fact]
    public async Task Usage_History_Reply_Echoes_The_Request_Id_To_The_Requester()
    {
        // 使用统计展开时段明细时，网页按请求编号等待应答：编号必须原样带回来
        var client = new RecordingClient();
        var handler = new CommandHandler(
            client, null, null, null, null,
            NullLogger<CommandHandler>.Instance);

        var method = typeof(CommandHandler).GetMethod("HandleQueryUsageHistoryAsync", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("HandleQueryUsageHistoryAsync not found");
        await (Task)method.Invoke(handler, new object?[]
        {
            "BOOKROOM-PC",
            new { date = "2026-12-12", requesterDeviceId = "web-1", requestId = "req-9" },
            "req-9",
        })!;

        var reply = Assert.IsType<QueryHistoryResponse>(Assert.Single(client.Sent));
        Assert.Equal(MessageType.QueryHistory, reply.Type);
        Assert.Equal("web-1", reply.DeviceId);
        Assert.Equal("req-9", reply.RequestId);
    }
}
