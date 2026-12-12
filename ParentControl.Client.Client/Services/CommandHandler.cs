using Microsoft.Extensions.Logging;
using System.Text.Json;
using ParentControl.Shared.Protocol;

namespace ParentControl.Client.Client.Services;

/// <summary>
/// 命令处理器 - 处理来自服务器的远程命令
/// </summary>
public class CommandHandler : IDisposable
{
    private readonly RemoteControlClient _client;
    private readonly System.Action? _onLockScreen;
    private readonly System.Action? _onShutdown;
    private readonly System.Action<object>? _onUpdateConfig;
    private readonly System.Func<DateOnly, object?>? _getUsageByDate;
    private readonly System.Func<string, ResponseMessage>? _launchApp;
    private readonly ILogger<CommandHandler> _logger;

    public CommandHandler(
        RemoteControlClient client,
        System.Action? onLockScreen,
        System.Action? onShutdown,
        System.Action<object>? onUpdateConfig,
        System.Func<DateOnly, object?>? getUsageByDate,
        ILogger<CommandHandler> logger,
        System.Func<string, ResponseMessage>? launchApp = null)
    {
        _client = client;
        _onLockScreen = onLockScreen;
        _onShutdown = onShutdown;
        _onUpdateConfig = onUpdateConfig;
        _getUsageByDate = getUsageByDate;
        _launchApp = launchApp;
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
            // 启动异步任务处理命令，不阻塞消息接收
            _ = Task.Run(() => HandleCommandAsync(commandMessage));
        }
        else
        {
            _logger.LogDebug($"Received non-command message: {message.Type}");
        }
    }

    /// <summary>
    /// 处理远程命令（异步）
    /// </summary>
    private async Task HandleCommandAsync(CommandMessage commandMessage)
    {
        _logger.LogInformation($"Received command: {commandMessage.Action}");

        // 请求方带上自己的设备 ID 时结果回给请求方，否则沿用旧规则回给目标设备。
        var hasRequester = TryReadDataProperty(commandMessage.Data, "requesterDeviceId", out var requesterDeviceId);
        var replyTo = hasRequester && !string.IsNullOrWhiteSpace(requesterDeviceId)
            ? requesterDeviceId
            : commandMessage.DeviceId;
        TryReadDataProperty(commandMessage.Data, "requestId", out var requestId);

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
                case RemoteActionType.QueryUsageHistory:
                    _logger.LogInformation("Handling QueryUsageHistory command");
                    await HandleQueryUsageHistoryAsync(commandMessage.DeviceId, commandMessage.Data);
                    return; // 单独发送响应
                case RemoteActionType.LaunchApp:
                    await HandleLaunchAppAsync(commandMessage, replyTo, requestId);
                    return; // 单独发送响应
                default:
                    // 不认识的指令必须如实回失败，否则请求方会把“没有执行”当成成功。
                    _logger.LogWarning($"Unknown command: {commandMessage.Action}");
                    await SendResponseAsync(replyTo, requestId, false, $"不支持的指令: {commandMessage.Action}");
                    return;
            }

            // 发送响应
            await SendResponseAsync(replyTo, requestId, true, "Command executed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error executing command: {commandMessage.Action}");
            await SendResponseAsync(replyTo, requestId, false, $"Error: {ex.Message}");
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
    /// 启动应用。指令只携带应用编号，由宿主决定这个编号对应哪个程序。
    /// </summary>
    private async Task HandleLaunchAppAsync(CommandMessage commandMessage, string replyTo, string? requestId)
    {
        _logger.LogInformation("Handling LaunchApp command");

        ResponseMessage? response = null;
        if (_launchApp is not null &&
            TryReadDataProperty(commandMessage.Data, "appId", out var appId) &&
            !string.IsNullOrWhiteSpace(appId))
        {
            response = _launchApp(appId.Trim());
        }

        response ??= new ResponseMessage
        {
            Success = false,
            Message = "无法启动：当前客户端不支持远程启动，或指令缺少应用编号"
        };
        response.Type = MessageType.Response;
        response.DeviceId = replyTo;
        response.RequestId ??= requestId;

        await _client.SendMessageAsync(response);
        _logger.LogInformation(
            $"LaunchApp response sent: success={response.Success}, message={response.Message}");
    }

    /// <summary>
    /// 处理查询历史使用记录请求
    /// </summary>
    private async Task HandleQueryUsageHistoryAsync(string deviceId, object? data)
    {
        try
        {
            DateOnly targetDate = DateOnly.FromDateTime(DateTime.Today);
            string requesterDeviceId = deviceId; // 默认使用 PC 的 deviceId（兼容旧版本）

            _logger.LogInformation($"=== HandleQueryUsageHistoryAsync ===");
            _logger.LogInformation($"Original deviceId parameter: {deviceId}");
            _logger.LogInformation($"Data type: {data?.GetType().FullName ?? "null"}");

            if (data != null)
            {
                try
                {
                    // 统一使用 JSON 序列化/反序列化来处理 data
                    var jsonOptions = new System.Text.Json.JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };
                    var dataJson = System.Text.Json.JsonSerializer.Serialize(data, jsonOptions);
                    _logger.LogInformation($"Data serialized to JSON: {dataJson}");

                    var dataDict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(dataJson, jsonOptions);
                    if (dataDict != null)
                    {
                        // 获取 requesterDeviceId
                        if (dataDict.TryGetValue("requesterDeviceId", out var reqIdObj) && reqIdObj != null)
                        {
                            var reqId = reqIdObj.ToString();
                            _logger.LogInformation($"Found requesterDeviceId: {reqId}");
                            if (!string.IsNullOrEmpty(reqId))
                            {
                                requesterDeviceId = reqId;
                            }
                        }
                        else
                        {
                            _logger.LogWarning("requesterDeviceId not found in data dictionary");
                        }

                        // 获取 date
                        if (dataDict.TryGetValue("date", out var dateObj) && dateObj != null)
                        {
                            var dateString = dateObj.ToString();
                            _logger.LogInformation($"Found date: {dateString}");
                            if (!string.IsNullOrEmpty(dateString))
                            {
                                if (DateOnly.TryParse(dateString, out var parsedDate))
                                {
                                    targetDate = parsedDate;
                                }
                                else if (DateOnly.TryParseExact(dateString, "yyyyMMdd", out var parsedDate2))
                                {
                                    targetDate = parsedDate2;
                                }
                            }
                        }
                    }
                }
                catch (Exception parseEx)
                {
                    _logger.LogError(parseEx, "Error parsing data, using defaults");
                }
            }
            else
            {
                _logger.LogWarning("Data is null, using defaults");
            }

            _logger.LogInformation($"=== Final values ===");
            _logger.LogInformation($"requesterDeviceId: {requesterDeviceId}");
            _logger.LogInformation($"targetDate: {targetDate:yyyy-MM-dd}");

            // 调用 getUsageByDate 查询历史数据
            var usageData = _getUsageByDate?.Invoke(targetDate);
            _logger.LogInformation($"GetUsageByDate result: {usageData != null}");

            // 将 Models.DailyUsageRecord 转换为 Protocol.DailyUsageRecord
            DailyUsageRecord? protocolUsageData = null;
            if (usageData != null)
            {
                var jsonOptions = new System.Text.Json.JsonSerializerOptions
                {
                    PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
                };
                var json = System.Text.Json.JsonSerializer.Serialize(usageData, jsonOptions);
                protocolUsageData = System.Text.Json.JsonSerializer.Deserialize<DailyUsageRecord>(json, jsonOptions);
            }

            var response = new QueryHistoryResponse
            {
                Type = MessageType.QueryHistory,
                DeviceId = requesterDeviceId,
                Success = protocolUsageData != null,
                Date = targetDate,
                UsageData = protocolUsageData,
                ErrorMessage = protocolUsageData == null ? $"未找到 {targetDate:yyyy-MM-dd} 的使用数据" : string.Empty
            };

            _logger.LogInformation($"=== Sending Response ===");
            _logger.LogInformation($"DeviceId: {response.DeviceId}");
            _logger.LogInformation($"Success: {response.Success}");

            await _client.SendMessageAsync(response);
            _logger.LogInformation($"Response sent successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to handle QueryUsageHistory");

            var errorResponse = new QueryHistoryResponse
            {
                Type = MessageType.QueryHistory,
                DeviceId = deviceId,
                Success = false,
                ErrorMessage = ex.Message
            };
            await _client.SendMessageAsync(errorResponse);
        }
    }

    /// <summary>
    /// 发送响应（异步）
    /// </summary>
    private async Task SendResponseAsync(string replyToDeviceId, string? requestId, bool success, string message)
    {
        var response = new ResponseMessage
        {
            Type = MessageType.Response,
            DeviceId = replyToDeviceId,
            Success = success,
            Message = message,
            RequestId = requestId
        };

        await _client.SendMessageAsync(response);
        _logger.LogDebug($"Sent response: {message}");
    }

    /// <summary>
    /// 读取指令 data 里的字符串属性。data 可能是 JsonElement，也可能是普通对象。
    /// </summary>
    private bool TryReadDataProperty(object? data, string name, out string? value)
    {
        value = null;
        if (data is null)
        {
            return false;
        }

        try
        {
            var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var dataJson = JsonSerializer.Serialize(data, jsonOptions);
            var properties = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(dataJson, jsonOptions);
            if (properties is null ||
                !properties.TryGetValue(name, out var element) ||
                element.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            value = element.GetString();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogDebug($"Could not read '{name}' from command data: {ex.Message}");
            return false;
        }
    }

    public void Dispose()
    {
        _client.MessageReceived -= OnMessageReceived;
    }
}
