using Microsoft.Extensions.Logging;
using ParentControl.Shared.Protocol;

namespace ParentControl.Client.Client.Services;

/// <summary>
/// 命令处理器 - 处理来自服务器的远程命令
/// </summary>
public class CommandHandler
{
    private readonly RemoteControlClient _client;
    private readonly System.Action? _onLockScreen;
    private readonly System.Action? _onShutdown;
    private readonly System.Action<object>? _onUpdateConfig;
    private readonly ILogger<CommandHandler> _logger;

    public CommandHandler(
        RemoteControlClient client,
        System.Action? onLockScreen,
        System.Action? onShutdown,
        System.Action<object>? onUpdateConfig,
        ILogger<CommandHandler> logger)
    {
        _client = client;
        _onLockScreen = onLockScreen;
        _onShutdown = onShutdown;
        _onUpdateConfig = onUpdateConfig;
        _logger = logger;

        // 订阅消息事件
        _client.MessageReceived += OnMessageReceived;
    }

    private void OnMessageReceived(object? sender, Message message)
    {
        _logger.LogInformation($"OnMessageReceived called, message type: {message.Type}");

        if (message is CommandMessage commandMessage)
        {
            _logger.LogInformation($"Received CommandMessage, Action: {commandMessage.Action}, DeviceId: {commandMessage.DeviceId}");
            _logger.LogInformation($"Command data type: {commandMessage.Data?.GetType().Name ?? "null"}");
            _logger.LogInformation($"Command data: {System.Text.Json.JsonSerializer.Serialize(commandMessage.Data)}");
            HandleCommand(commandMessage);
        }
        else
        {
            _logger.LogDebug($"Received non-command message: {message.Type}");
        }
    }

    /// <summary>
    /// 处理远程命令
    /// </summary>
    private void HandleCommand(CommandMessage commandMessage)
    {
        _logger.LogInformation($"Received command: {commandMessage.Action}");

        try
        {
            switch (commandMessage.Action)
            {
                case RemoteActionType.LockScreen:
                    LockScreen();
                    break;
                case RemoteActionType.Shutdown:
                    Shutdown();
                    break;
                case RemoteActionType.UpdateConfig:
                    if (commandMessage.Data != null)
                    {
                        UpdateConfig(commandMessage.Data);
                    }
                    break;
                default:
                    _logger.LogWarning($"Unknown command: {commandMessage.Action}");
                    break;
            }

            // 发送响应
            SendResponse(commandMessage.DeviceId, true, "Command executed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error executing command: {commandMessage.Action}");
            SendResponse(commandMessage.DeviceId, false, $"Error: {ex.Message}");
        }
    }

    /// <summary>
    /// 锁定屏幕
    /// </summary>
    public void LockScreen()
    {
        _logger.LogInformation("Executing LockScreen command");
        _onLockScreen?.Invoke();
    }

    /// <summary>
    /// 关机
    /// </summary>
    public void Shutdown()
    {
        _logger.LogInformation("Executing Shutdown command");
        _onShutdown?.Invoke();
    }

    /// <summary>
    /// 更新配置
    /// </summary>
    public void UpdateConfig(object config)
    {
        _logger.LogInformation("Executing UpdateConfig command");
        _onUpdateConfig?.Invoke(config);
    }

    /// <summary>
    /// 发送响应
    /// </summary>
    private async void SendResponse(string deviceId, bool success, string message)
    {
        var response = new ResponseMessage
        {
            Type = MessageType.Response,
            DeviceId = deviceId,
            Success = success,
            Message = message
        };

        await _client.SendMessageAsync(response);
        _logger.LogDebug($"Sent response: {message}");
    }

    public void Dispose()
    {
        _client.MessageReceived -= OnMessageReceived;
    }
}
