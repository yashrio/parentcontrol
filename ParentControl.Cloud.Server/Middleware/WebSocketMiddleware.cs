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
    private readonly RequestDelegate _next;
    private readonly ILogger<WebSocketMiddleware> _logger;

    public WebSocketMiddleware(RequestDelegate next, ILogger<WebSocketMiddleware> logger)
    {
        _next = next;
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

        // 接受 WebSocket 连接
        using var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        var connectionId = Guid.NewGuid().ToString();

        _logger.LogInformation($"WebSocket connection established: {connectionId} for device: {deviceId}");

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

                    _logger.LogDebug($"Received message from {deviceId}: {messageJson}");

                    // 处理消息
                    await ProcessMessage(
                        messageJson,
                        deviceId,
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
                            await ForwardResponseToRequester(responseMessage, deviceId, connectionManager);
                        }
                    }
                    break;

                case MessageType.Command:
                    _logger.LogInformation($"Command message received from {deviceId}, forwarding to device");
                    var commandMessage = JsonSerializer.Deserialize<CommandMessage>(messageJson, _jsonOptions);
                    if (commandMessage != null)
                    {
                        await ForwardCommandToDevice(
                            commandMessage, deviceId, webSocket, connectionManager, deviceManager);
                    }
                    break;

                case MessageType.Config:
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
                        await ForwardQueryHistoryResponse(queryHistoryMessage, deviceId, connectionManager, deviceManager);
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
        _logger.LogInformation($"Command data: {JsonSerializer.Serialize(command.Data, _jsonOptions)}");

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
    /// 把设备返回的指令结果转发给请求方
    /// </summary>
    private async Task ForwardResponseToRequester(
        ResponseMessage response,
        string senderDeviceId,
        ConnectionManager connectionManager)
    {
        var targetDeviceId = response.DeviceId;
        _logger.LogInformation($"Response from {senderDeviceId}, forwarding to: {targetDeviceId}");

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
            var messageJson = JsonSerializer.Serialize(response, _jsonOptions);
            var messageBytes = Encoding.UTF8.GetBytes(messageJson);

            await targetSocket.SendAsync(
                new ArraySegment<byte>(messageBytes),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);

            _logger.LogInformation($"Response forwarded successfully to {targetDeviceId}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Failed to forward response to {targetDeviceId}");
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
        _logger.LogInformation($"Config data: {JsonSerializer.Serialize(config.Data, _jsonOptions)}");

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

    /// <summary>
    /// 转发历史查询响应消息到请求设备（H5）
    /// </summary>
    private async Task ForwardQueryHistoryResponse(
        QueryHistoryResponse response,
        string senderDeviceId,
        ConnectionManager connectionManager,
        DeviceManager deviceManager)
    {
        // 响应中的 DeviceId 应该是请求者（H5）的 deviceId
        var targetDeviceId = response.DeviceId;
        _logger.LogInformation($"QueryHistory response from {senderDeviceId}, forwarding to: {targetDeviceId}");

        // 获取目标设备（H5）的连接
        var targetSocket = connectionManager.GetDeviceConnection(targetDeviceId);
        if (targetSocket == null)
        {
            _logger.LogWarning($"Target H5 device not connected: {targetDeviceId}");
            return;
        }

        if (targetSocket.State != WebSocketState.Open)
        {
            _logger.LogWarning($"Target H5 device socket not open: {targetDeviceId}, state: {targetSocket.State}");
            return;
        }

        try
        {
            var messageJson = JsonSerializer.Serialize(response, _jsonOptions);
            var messageBytes = Encoding.UTF8.GetBytes(messageJson);

            await targetSocket.SendAsync(
                new ArraySegment<byte>(messageBytes),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);

            _logger.LogInformation($"QueryHistory response forwarded successfully to {targetDeviceId}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Failed to forward QueryHistory response to {targetDeviceId}");
        }
    }
}
