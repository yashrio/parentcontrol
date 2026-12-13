using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ParentControl.Cloud.Server.Services;
using ParentControl.Shared.Auth;
using ParentControl.Shared.Protocol;

namespace ParentControl.Cloud.Server.Middleware;

/// <summary>
/// WebSocket 中间件 - 处理 WebSocket 连接和消息路由
/// </summary>
public class WebSocketMiddleware
{
    /// <summary>
    /// 超过这个长度的消息不把内容写进日志。
    /// </summary>
    private const int LargeMessageLogThreshold = 2048;

    private readonly RequestDelegate _next;
    private readonly WebAuthService _webAuthService;
    private readonly ILogger<WebSocketMiddleware> _logger;

    public WebSocketMiddleware(
        RequestDelegate next,
        WebAuthService webAuthService,
        ILogger<WebSocketMiddleware> logger)
    {
        _next = next;
        _webAuthService = webAuthService;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ConnectionManager connectionManager,
        DeviceManager deviceManager)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            await _next(context);
            return;
        }

        // 从查询参数获取设备 ID 和 Token
        var deviceId = context.Request.Query["deviceId"].ToString();
        var token = context.Request.Query["token"].ToString();

        _logger.LogInformation($"WebSocket connection request from device: {deviceId}");

        // 验证 Token
        if (!TokenService.ValidateToken(token, deviceId))
        {
            _logger.LogWarning($"Invalid token for device: {deviceId}");
            context.Response.StatusCode = 401;
            await context.Response.WriteAsync("Unauthorized: Invalid token");
            return;
        }

        // 网页控制台必须带有效的登录令牌；电脑端连接不带，只能上报数据，不能发指令。
        var isWebClient = string.Equals(
            context.Request.Query["client"].ToString(), "web", StringComparison.OrdinalIgnoreCase);
        var sessionToken = context.Request.Query["auth"].ToString();
        var isAuthenticated = _webAuthService.TryGetSession(sessionToken, out _);
        if ((isWebClient || !string.IsNullOrEmpty(sessionToken)) && !isAuthenticated)
        {
            _logger.LogWarning($"Rejected web console connection without a valid login: {deviceId}");
            context.Response.StatusCode = 401;
            await context.Response.WriteAsync("Unauthorized: web login required");
            return;
        }

        // 接受 WebSocket 连接
        using var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        var connectionId = Guid.NewGuid().ToString();

        _logger.LogInformation(
            $"WebSocket connection established: {connectionId} for device: {deviceId}, authenticated: {isAuthenticated}");

        // 添加连接到管理器
        connectionManager.AddConnection(connectionId, webSocket);
        connectionManager.AssociateDevice(deviceId, connectionId);

        try
        {
            // 处理 WebSocket 消息
            await HandleWebSocketConnection(
                webSocket,
                connectionId,
                deviceId,
                isAuthenticated,
                connectionManager,
                deviceManager);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error handling WebSocket connection: {connectionId}");
        }
        finally
        {
            // 清理连接
            connectionManager.RemoveConnection(connectionId);
            deviceManager.MarkDeviceOffline(deviceId);
            _logger.LogInformation($"WebSocket connection closed: {connectionId}");
        }
    }

    /// <summary>
    /// 处理 WebSocket 连接的消息循环
    /// </summary>
    private async Task HandleWebSocketConnection(
        WebSocket webSocket,
        string connectionId,
        string deviceId,
        bool isAuthenticated,
        ConnectionManager connectionManager,
        DeviceManager deviceManager)
    {
        var buffer = new byte[4096];

        while (webSocket.State == WebSocketState.Open)
        {
            try
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;

                do
                {
                    result = await webSocket.ReceiveAsync(
                        new ArraySegment<byte>(buffer),
                        CancellationToken.None);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        _logger.LogInformation($"WebSocket close received: {connectionId}");
                        return;
                    }

                    ms.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    var messageBytes = ms.ToArray();
                    var messageJson = Encoding.UTF8.GetString(messageBytes);

                    // 截图之类的大消息只记长度，不把内容写进日志。
                    _logger.LogDebug(messageJson.Length > LargeMessageLogThreshold
                        ? $"Received message from {deviceId}: {messageJson.Length} chars"
                        : $"Received message from {deviceId}: {messageJson}");

                    // 处理消息
                    await ProcessMessage(
                        messageJson,
                        deviceId,
                        isAuthenticated,
                        webSocket,
                        deviceManager,
                        connectionManager);
                }
            }
            catch (WebSocketException ex)
            {
                _logger.LogWarning(ex, $"WebSocket exception: {connectionId}");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error processing WebSocket message: {connectionId}");
            }
        }
    }

    /// <summary>
    /// JSON 序列化选项（使用反射解析器支持 AOT）
    /// </summary>
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    /// <summary>
    /// 处理收到的消息
    /// </summary>
    private async Task ProcessMessage(
        string messageJson,
        string deviceId,
        bool isAuthenticated,
        WebSocket webSocket,
        DeviceManager deviceManager,
        ConnectionManager connectionManager)
    {
        try
        {
            var message = JsonSerializer.Deserialize<Message>(messageJson, _jsonOptions);

            if (message == null)
            {
                _logger.LogWarning($"Failed to deserialize message from {deviceId}");
                return;
            }

            switch (message.Type)
            {
                case MessageType.Heartbeat:
                    await HandleHeartbeat(deviceId, webSocket);
                    break;

                case MessageType.Status:
                    var statusMessage = JsonSerializer.Deserialize<StatusMessage>(messageJson, _jsonOptions);
                    if (statusMessage?.Status != null)
                    {
                        HandleStatusUpdate(deviceId, statusMessage.Status, deviceManager);
                    }
                    break;

                case MessageType.Response:
                    var responseMessage = JsonSerializer.Deserialize<ResponseMessage>(messageJson, _jsonOptions);
                    if (responseMessage != null)
                    {
                        _logger.LogInformation($"Response from {deviceId}: {responseMessage.Message}");

                        // 结果回给发出指令的请求方。旧版客户端把结果回给目标设备自己，这种情况不回发。
                        if (!string.Equals(responseMessage.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase))
                        {
                            await ForwardToRequester(
                                responseMessage, responseMessage.DeviceId, deviceId, connectionManager, "response");
                        }
                    }
                    break;

                case MessageType.Command:
                    // 指令只能来自已登录的网页；电脑端连接和未登录的连接都没有这个权限。
                    if (!isAuthenticated)
                    {
                        LogRejectedCommand(deviceId, message.Type);
                        break;
                    }

                    _logger.LogInformation($"Command message received from {deviceId}, forwarding to device");
                    var commandMessage = JsonSerializer.Deserialize<CommandMessage>(messageJson, _jsonOptions);
                    if (commandMessage != null)
                    {
                        await ForwardCommandToDevice(
                            commandMessage, deviceId, webSocket, connectionManager, deviceManager);
                    }
                    break;

                case MessageType.Config:
                    if (!isAuthenticated)
                    {
                        LogRejectedCommand(deviceId, message.Type);
                        break;
                    }

                    _logger.LogInformation($"Config message received from {deviceId}, forwarding to device");
                    var configMessage = JsonSerializer.Deserialize<ConfigMessage>(messageJson, _jsonOptions);
                    if (configMessage != null)
                    {
                        await ForwardConfigToDevice(configMessage, connectionManager, deviceManager);
                    }
                    break;

                case MessageType.QueryHistory:
                    _logger.LogInformation($"QueryHistory response received from {deviceId}, forwarding to H5 client");
                    var queryHistoryMessage = JsonSerializer.Deserialize<QueryHistoryResponse>(messageJson, _jsonOptions);
                    if (queryHistoryMessage != null)
                    {
                        await ForwardToRequester(
                            queryHistoryMessage, queryHistoryMessage.DeviceId, deviceId, connectionManager, "query history response");
                    }
                    break;

                case MessageType.ScreenFrame:
                    var screenFrame = JsonSerializer.Deserialize<ScreenFrameMessage>(messageJson, _jsonOptions);
                    if (screenFrame != null)
                    {
                        // 画面只转给请求方，内容不进日志。
                        _logger.LogInformation(
                            $"Screen frame from {deviceId} for {screenFrame.DeviceId}: {screenFrame.Width}x{screenFrame.Height}");
                        await ForwardToRequester(
                            screenFrame, screenFrame.DeviceId, deviceId, connectionManager, "screen frame");
                    }
                    break;

                default:
                    _logger.LogWarning($"Unknown message type: {message.Type} from {deviceId}");
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error processing message from {deviceId}");
        }
    }

    private void LogRejectedCommand(string deviceId, MessageType type) =>
        _logger.LogWarning($"Rejected {type} message from a connection without web login: {deviceId}");

    /// <summary>
    /// 处理心跳消息
    /// </summary>
    private async Task HandleHeartbeat(string deviceId, WebSocket webSocket)
    {
        var response = new HeartbeatMessage
        {
            Type = MessageType.Heartbeat,
            DeviceId = "server"
        };

        var responseJson = JsonSerializer.Serialize(response, _jsonOptions);
        var responseBytes = Encoding.UTF8.GetBytes(responseJson);

        if (webSocket.State == WebSocketState.Open)
        {
            await webSocket.SendAsync(
                new ArraySegment<byte>(responseBytes),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);
        }

        _logger.LogDebug($"Heartbeat received and acknowledged from {deviceId}");
    }

    /// <summary>
    /// 处理状态更新消息
    /// </summary>
    private void HandleStatusUpdate(string deviceId, DeviceStatus status, DeviceManager deviceManager)
    {
        status.DeviceId = deviceId;
        status.LastSeen = DateTime.UtcNow;
        status.IsOnline = true;

        deviceManager.RegisterDevice(status);

        _logger.LogDebug($"Status updated for {deviceId}: Usage={status.UsageSeconds}s, Remaining={status.RemainingSeconds}s");
    }

    /// <summary>
    /// 转发命令消息到目标设备
    /// </summary>
    private async Task ForwardCommandToDevice(
        CommandMessage command,
        string senderDeviceId,
        WebSocket senderSocket,
        ConnectionManager connectionManager,
        DeviceManager deviceManager)
    {
        var targetDeviceId = command.DeviceId;
        _logger.LogInformation($"Forwarding command {command.Action} to device: {targetDeviceId}");

        // 获取目标设备的连接
        var targetSocket = connectionManager.GetDeviceConnection(targetDeviceId);
        if (targetSocket == null)
        {
            _logger.LogWarning($"Target device not connected: {targetDeviceId}");
            await ReplyCommandUndeliverable(command, senderDeviceId, senderSocket);
            return;
        }

        if (targetSocket.State != WebSocketState.Open)
        {
            _logger.LogWarning($"Target device socket not open: {targetDeviceId}, state: {targetSocket.State}");
            await ReplyCommandUndeliverable(command, senderDeviceId, senderSocket);
            return;
        }

        try
        {
            var messageJson = JsonSerializer.Serialize(command, _jsonOptions);
            var messageBytes = Encoding.UTF8.GetBytes(messageJson);

            await targetSocket.SendAsync(
                new ArraySegment<byte>(messageBytes),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);

            _logger.LogInformation($"Command forwarded successfully to {targetDeviceId}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Failed to forward command to {targetDeviceId}");
            await ReplyCommandUndeliverable(command, senderDeviceId, senderSocket);
        }
    }

    /// <summary>
    /// 指令送不到目标设备时，把失败结果回给发出指令的一方，而不是只写日志。
    /// </summary>
    private async Task ReplyCommandUndeliverable(
        CommandMessage command,
        string senderDeviceId,
        WebSocket senderSocket)
    {
        try
        {
            if (senderSocket.State != WebSocketState.Open)
            {
                return;
            }

            var response = new ResponseMessage
            {
                Type = MessageType.Response,
                DeviceId = senderDeviceId,
                Success = false,
                Message = "设备不在线或未连接，指令没有送达",
                RequestId = ReadRequestId(command.Data)
            };
            var messageBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(response, _jsonOptions));

            await senderSocket.SendAsync(
                new ArraySegment<byte>(messageBytes),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Failed to report undeliverable command from {senderDeviceId}");
        }
    }

    private static string? ReadRequestId(object? data)
    {
        if (data is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var name in new[] { "requestId", "RequestId" })
        {
            if (element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String)
            {
                return property.GetString();
            }
        }

        return null;
    }

    /// <summary>
    /// 把电脑返回的消息（指令结果、使用记录、屏幕画面）转发给请求方连接。
    /// 消息里的 DeviceId 必须是请求方的设备 ID。
    /// </summary>
    private async Task ForwardToRequester<TMessage>(
        TMessage message,
        string targetDeviceId,
        string senderDeviceId,
        ConnectionManager connectionManager,
        string description) where TMessage : Message
    {
        _logger.LogInformation($"Forwarding {description} from {senderDeviceId} to: {targetDeviceId}");

        var targetSocket = connectionManager.GetDeviceConnection(targetDeviceId);
        if (targetSocket == null)
        {
            _logger.LogWarning($"Requesting device not connected: {targetDeviceId}");
            return;
        }

        if (targetSocket.State != WebSocketState.Open)
        {
            _logger.LogWarning($"Requesting device socket not open: {targetDeviceId}, state: {targetSocket.State}");
            return;
        }

        try
        {
            var messageJson = JsonSerializer.Serialize(message, message.GetType(), _jsonOptions);
            var messageBytes = Encoding.UTF8.GetBytes(messageJson);

            await targetSocket.SendAsync(
                new ArraySegment<byte>(messageBytes),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);

            _logger.LogInformation($"{description} forwarded successfully to {targetDeviceId}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Failed to forward {description} to {targetDeviceId}");
        }
    }

    /// <summary>
    /// 转发配置消息到目标设备
    /// </summary>
    private async Task ForwardConfigToDevice(
        ConfigMessage config,
        ConnectionManager connectionManager,
        DeviceManager deviceManager)
    {
        var targetDeviceId = config.DeviceId;
        _logger.LogInformation($"Forwarding config to device: {targetDeviceId}");

        // 获取目标设备的连接
        var targetSocket = connectionManager.GetDeviceConnection(targetDeviceId);
        if (targetSocket == null)
        {
            _logger.LogWarning($"Target device not connected: {targetDeviceId}");
            return;
        }

        if (targetSocket.State != WebSocketState.Open)
        {
            _logger.LogWarning($"Target device socket not open: {targetDeviceId}, state: {targetSocket.State}");
            return;
        }

        try
        {
            var messageJson = JsonSerializer.Serialize(config, _jsonOptions);
            var messageBytes = Encoding.UTF8.GetBytes(messageJson);

            await targetSocket.SendAsync(
                new ArraySegment<byte>(messageBytes),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);

            _logger.LogInformation($"Config forwarded successfully to {targetDeviceId}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Failed to forward config to {targetDeviceId}");
        }
    }
}
