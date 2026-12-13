using Microsoft.Extensions.Logging;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using ParentControl.Shared.Auth;
using ParentControl.Shared.Cryptography;
using ParentControl.Shared.Protocol;

namespace ParentControl.Client.Client.Services;

/// <summary>
/// 远程控制客户端 - WebSocket 客户端实现
/// </summary>
public class RemoteControlClient : IDisposable
{
    private readonly string _serverUrl;
    private readonly string _deviceId;
    private readonly string _token;
    private readonly ILogger<RemoteControlClient> _logger;
    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private ClientWebSocket? _webSocket;
    private Task? _receiveTask;
    private bool _isConnected;
    private bool _disposed;

    /// <summary>
    /// 超过这个长度的消息不把内容写进日志。
    /// </summary>
    private const int LargeMessageLogThreshold = 2048;

    public event EventHandler<Message>? MessageReceived;
    public event EventHandler<bool>? ConnectionStateChanged;

    public bool IsConnected => _isConnected;

    public RemoteControlClient(
        string serverUrl,
        string deviceId,
        string token,
        ILogger<RemoteControlClient> logger)
    {
        _serverUrl = serverUrl;
        _deviceId = deviceId;
        _token = token;
        _logger = logger;
    }

    /// <summary>
    /// 连接到服务器
    /// </summary>
    public async Task ConnectAsync()
    {
        if (_webSocket != null && _webSocket.State == WebSocketState.Open)
        {
            _logger.LogInformation("Already connected");
            return;
        }

        try
        {
            _webSocket = new ClientWebSocket();
            var uri = new Uri($"{_serverUrl}?deviceId={Uri.EscapeDataString(_deviceId)}&token={Uri.EscapeDataString(_token)}");
            
            _logger.LogInformation($"Connecting to {uri}...");
            await _webSocket.ConnectAsync(uri, _cancellationTokenSource.Token);
            
            _isConnected = true;
            ConnectionStateChanged?.Invoke(this, true);
            _logger.LogInformation("Connected successfully");

            // 开始接收消息
            _receiveTask = ReceiveMessagesAsync();
        }
        catch (Exception ex)
        {
            _isConnected = false;
            ConnectionStateChanged?.Invoke(this, false);
            _logger.LogError(ex, "Failed to connect");
            throw;
        }
    }

    /// <summary>
    /// 断开连接
    /// </summary>
    public async Task DisconnectAsync()
    {
        if (_webSocket == null)
        {
            return;
        }

        try
        {
            await _webSocket.CloseAsync(
                WebSocketCloseStatus.NormalClosure,
                "Disconnecting",
                _cancellationTokenSource.Token);
            
            _isConnected = false;
            ConnectionStateChanged?.Invoke(this, false);
            _logger.LogInformation("Disconnected successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while disconnecting");
        }
    }

    /// <summary>
    /// 发送消息
    /// </summary>
    public virtual async Task SendMessageAsync(Message message)
    {
        if (_webSocket == null || _webSocket.State != WebSocketState.Open)
        {
            throw new InvalidOperationException("Not connected");
        }

        // 使用实际类型序列化，确保所有子类属性都被包含
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };
        // 添加 DateOnly 转换器支持
        options.Converters.Add(new DateOnlyJsonConverter());
        options.Converters.Add(new NullableDateOnlyJsonConverter());

        string messageJson = JsonSerializer.Serialize(message, message.GetType(), options);
        // 截图等大消息只记类型和长度，不把内容写进日志。
        if (messageJson.Length > LargeMessageLogThreshold)
        {
            _logger.LogInformation($"Sending message: type={message.Type}, {messageJson.Length} chars");
        }
        else
        {
            _logger.LogInformation($"Sending message: {messageJson}");
        }
        var messageBytes = Encoding.UTF8.GetBytes(messageJson);

        await _webSocket.SendAsync(
            new ArraySegment<byte>(messageBytes),
            WebSocketMessageType.Text,
            true,
            _cancellationTokenSource.Token);
        _logger.LogInformation("Message sent successfully");
    }

    /// <summary>
    /// 发送心跳
    /// </summary>
    public async Task SendHeartbeatAsync()
    {
        var heartbeat = new HeartbeatMessage
        {
            Type = MessageType.Heartbeat,
            DeviceId = _deviceId
        };

        await SendMessageAsync(heartbeat);
        _logger.LogDebug("Heartbeat sent");
    }

    /// <summary>
    /// 接收消息循环
    /// </summary>
    private async Task ReceiveMessagesAsync()
    {
        var buffer = new byte[4096];

        while (_webSocket != null && _webSocket.State == WebSocketState.Open && !_cancellationTokenSource.Token.IsCancellationRequested)
        {
            try
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;

                do
                {
                    result = await _webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), _cancellationTokenSource.Token);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        _logger.LogInformation("Server closed connection");
                        await HandleDisconnection();
                        return;
                    }

                    ms.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                var messageBytes = ms.ToArray();
                var messageJson = Encoding.UTF8.GetString(messageBytes);

                if (messageJson.Length > LargeMessageLogThreshold)
                {
                    _logger.LogInformation($"[RemoteControlClient] Received message: {messageJson.Length} chars");
                }
                else
                {
                    _logger.LogInformation($"[RemoteControlClient] Received raw message: {messageJson}");
                }

                // 先解析为基类获取消息类型
                _logger.LogInformation($"[RemoteControlClient] Parsing message type...");
                var baseMessage = JsonSerializer.Deserialize<Message>(messageJson, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (baseMessage == null)
                {
                    _logger.LogWarning("[RemoteControlClient] Failed to parse base message");
                    continue;
                }

                _logger.LogInformation($"[RemoteControlClient] Message type: {baseMessage.Type} ({(int)baseMessage.Type})");

                // 根据类型反序列化为具体类型
                Message? message = baseMessage.Type switch
                {
                    MessageType.Heartbeat => JsonSerializer.Deserialize<HeartbeatMessage>(messageJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }),
                    MessageType.Status => JsonSerializer.Deserialize<StatusMessage>(messageJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }),
                    MessageType.Command => JsonSerializer.Deserialize<CommandMessage>(messageJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }),
                    MessageType.Config => JsonSerializer.Deserialize<ConfigMessage>(messageJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }),
                    MessageType.Response => JsonSerializer.Deserialize<ResponseMessage>(messageJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }),
                    MessageType.QueryHistory => JsonSerializer.Deserialize<QueryHistoryResponse>(messageJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }),
                    MessageType.ScreenFrame => JsonSerializer.Deserialize<ScreenFrameMessage>(messageJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }),
                    _ => null
                };

                if (message != null)
                {
                    _logger.LogInformation($"[RemoteControlClient] Message deserialized successfully, concrete type: {message.GetType().Name}");
                    _logger.LogInformation($"[RemoteControlClient] Invoking MessageReceived event...");
                    MessageReceived?.Invoke(this, message);
                    _logger.LogInformation($"[RemoteControlClient] MessageReceived event invoked");
                }
                else
                {
                    _logger.LogWarning($"[RemoteControlClient] Failed to deserialize message for type: {baseMessage.Type}");
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Receive task cancelled");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error receiving message");
                await HandleDisconnection();
                break;
            }
        }
    }

    /// <summary>
    /// 处理断开连接
    /// </summary>
    private async Task HandleDisconnection()
    {
        _isConnected = false;
        ConnectionStateChanged?.Invoke(this, false);
        _logger.LogWarning("Disconnected, will attempt to reconnect");
        
        // TODO: 实现自动重连逻辑
        await Task.Delay(TimeSpan.FromSeconds(5), _cancellationTokenSource.Token);
        
        try
        {
            await ConnectAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reconnect");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cancellationTokenSource.Cancel();
        _webSocket?.Dispose();
        _cancellationTokenSource.Dispose();
        
        try
        {
            _receiveTask?.Wait(TimeSpan.FromSeconds(5));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error waiting for receive task");
        }
    }
}
