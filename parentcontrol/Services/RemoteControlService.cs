using Microsoft.Extensions.Logging;
using ParentControl.Client.Client.Services;
using ParentControl.Shared.Protocol;
using parentcontrol.Models;
using System.Text.Json;

namespace parentcontrol.Services;

/// <summary>
/// 远程控制服务 - 管理远程控制客户端的生命周期
/// </summary>
public class RemoteControlService : IDisposable
{
    private readonly RemoteControlClient _client;
    private readonly CommandHandler _commandHandler;
    private readonly StatusReporter _statusReporter;
    private readonly SettingsService _settingsService;
    private readonly MonitorService _monitorService;
    private readonly ILogger<RemoteControlService> _logger;
    private readonly string _deviceId;
    private readonly string _token;
    private bool _disposed;

    public event EventHandler<bool>? ConnectionStateChanged;
    public event EventHandler<string>? ConnectionError;

    public bool IsConnected => _client.IsConnected;

    public RemoteControlService(
        string serverUrl,
        string deviceId,
        string token,
        SettingsService settingsService,
        MonitorService monitorService,
        ILoggerFactory loggerFactory)
    {
        _deviceId = deviceId;
        _token = token;
        _settingsService = settingsService;
        _monitorService = monitorService;
        _logger = loggerFactory.CreateLogger<RemoteControlService>();

        // 创建远程控制客户端
        _client = new RemoteControlClient(
            serverUrl,
            deviceId,
            token,
            loggerFactory.CreateLogger<ParentControl.Client.Client.Services.RemoteControlClient>());

        // 订阅连接状态变化事件
        _client.ConnectionStateChanged += (s, connected) =>
        {
            _logger.LogInformation($"Connection state changed: {connected}");
            ConnectionStateChanged?.Invoke(this, connected);
        };

        // 创建命令处理器
        _commandHandler = new CommandHandler(
            _client,
            onLockScreen: () => SystemActionService.LockScreen(),
            onShutdown: () => SystemActionService.Shutdown(),
            onUpdateConfig: OnUpdateConfig,
            getUsageByDate: date => _settingsService.GetUsageByDate(date),
            loggerFactory.CreateLogger<ParentControl.Client.Client.Services.CommandHandler>());

        // 创建状态报告器
        _statusReporter = new StatusReporter(
            _client,
            deviceId,
            CreateDeviceStatus,
            loggerFactory.CreateLogger<ParentControl.Client.Client.Services.StatusReporter>());

        _logger.LogInformation("RemoteControlService initialized");
    }

    /// <summary>
    /// 连接到服务器
    /// </summary>
    public async Task ConnectAsync()
    {
        try
        {
            _logger.LogInformation($"Connecting to server...");
            await _client.ConnectAsync();
            _logger.LogInformation("Connected to server successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to server");
            ConnectionError?.Invoke(this, ex.Message);
            throw;
        }
    }

    /// <summary>
    /// 断开连接
    /// </summary>
    public async Task DisconnectAsync()
    {
        try
        {
            _logger.LogInformation("Disconnecting from server...");
            await _client.DisconnectAsync();
            _logger.LogInformation("Disconnected from server successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while disconnecting");
        }
    }

    /// <summary>
    /// 创建设备状态
    /// </summary>
    private DeviceStatus CreateDeviceStatus()
    {
        var status = new DeviceStatus
        {
            DeviceId = _deviceId,
            IsOnline = true,
            LastSeen = DateTime.UtcNow,
            IsLocked = _monitorService.IsLocked,
            UsageSeconds = _settingsService.Usage.TotalSeconds,
            RemainingSeconds = _settingsService.GetRemainingMinutes() * 60,

            // 配置摘要
            MaxDailyMinutes = _settingsService.Settings.MaxDailyMinutes,
            EnableDailyLimit = _settingsService.Settings.EnableDailyLimit,
            EnableTimeSlotLimit = _settingsService.Settings.EnableTimeSlotLimit,
            EnableAppBlocking = _settingsService.Settings.EnableAppBlocking,
            MonitorIntervalSeconds = _settingsService.Settings.MonitorIntervalSeconds,
            ActionOnTimeLimit = (RemoteActionType)_settingsService.Settings.ActionOnTimeLimit,
            TimeLimitWarningSeconds = _settingsService.Settings.TimeLimitWarningSeconds,
            TimeSlotsCount = _settingsService.Settings.AllowedTimeSlots.Count,
            BlockedAppsCount = _settingsService.Settings.BlockedApps.Count(a => a.IsEnabled),

            // 应用使用统计（只上报前10个应用）
            AppUsages = _settingsService.Usage.AppUsages
                .Select(a => new AppUsageInfo
                {
                    AppName = a.AppName,
                    ProcessName = a.ProcessName,
                    TotalSeconds = a.TotalSeconds,
                    IsActive = a.IsActive
                })
                .OrderByDescending(a => a.TotalSeconds)
                .Take(10)
                .ToList()
        };

        return status;
    }

    /// <summary>
    /// 更新配置
    /// </summary>
    private void OnUpdateConfig(object config)
    {
        try
        {
            _logger.LogInformation("Updating configuration...");
            _logger.LogInformation($"Config data type: {config.GetType().Name}");
            _logger.LogInformation($"Config data: {System.Text.Json.JsonSerializer.Serialize(config)}");

            AppSettings? newSettings = null;

            // 处理不同类型的配置数据
            if (config is AppSettings settings)
            {
                newSettings = settings;
            }
            else if (config is System.Text.Json.JsonElement jsonElement)
            {
                // 从 JsonElement 反序列化为 AppSettings
                _logger.LogInformation($"Config is JsonElement, raw text: {jsonElement.GetRawText()}");
                newSettings = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(jsonElement.GetRawText(), new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                _logger.LogInformation($"Deserialized from JsonElement: MonitorIntervalSeconds={newSettings?.MonitorIntervalSeconds}");
            }
            else if (config is string jsonString)
            {
                // 从 JSON 字符串反序列化
                newSettings = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(jsonString, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                _logger.LogInformation($"Deserialized from string: MonitorIntervalSeconds={newSettings?.MonitorIntervalSeconds}");
            }
            else if (config != null)
            {
                // 尝试使用 JSON 序列化/反序列化来转换
                var json = System.Text.Json.JsonSerializer.Serialize(config, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });
                _logger.LogInformation($"Serialized config to JSON: {json}");
                newSettings = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                _logger.LogInformation($"Deserialized from object: MonitorIntervalSeconds={newSettings?.MonitorIntervalSeconds}");
            }

            if (newSettings != null)
            {
                _logger.LogInformation($"Deserialized settings: MaxDailyMinutes={newSettings.MaxDailyMinutes}, MonitorIntervalSeconds={newSettings.MonitorIntervalSeconds}");

                // 更新设置
                _settingsService.Settings.MaxDailyMinutes = newSettings.MaxDailyMinutes;
                _settingsService.Settings.EnableDailyLimit = newSettings.EnableDailyLimit;
                _settingsService.Settings.EnableTimeSlotLimit = newSettings.EnableTimeSlotLimit;
                _settingsService.Settings.EnableAppBlocking = newSettings.EnableAppBlocking;
                _settingsService.Settings.ActionOnTimeLimit = newSettings.ActionOnTimeLimit;
                _settingsService.Settings.TimeLimitWarningSeconds = newSettings.TimeLimitWarningSeconds;
                _settingsService.Settings.MonitorIntervalSeconds = newSettings.MonitorIntervalSeconds;

                _logger.LogInformation($"Settings updated in memory: MonitorIntervalSeconds={_settingsService.Settings.MonitorIntervalSeconds}");

                // 更新时间段（如果提供）
                if (newSettings.AllowedTimeSlots.Count > 0)
                {
                    _settingsService.Settings.AllowedTimeSlots.Clear();
                    foreach (var slot in newSettings.AllowedTimeSlots)
                    {
                        _settingsService.Settings.AllowedTimeSlots.Add(slot);
                    }
                }

                // 更新阻止的程序列表（如果提供）
                if (newSettings.BlockedApps.Count > 0)
                {
                    _settingsService.Settings.BlockedApps.Clear();
                    foreach (var app in newSettings.BlockedApps)
                    {
                        _settingsService.Settings.BlockedApps.Add(app);
                    }
                }

                // 保存设置
                _settingsService.SaveSettings();

                _logger.LogInformation("Configuration updated successfully");
                _logger.LogInformation($"New MaxDailyMinutes: {_settingsService.Settings.MaxDailyMinutes}");
                _logger.LogInformation($"New EnableDailyLimit: {_settingsService.Settings.EnableDailyLimit}");
                _logger.LogInformation($"New MonitorIntervalSeconds: {_settingsService.Settings.MonitorIntervalSeconds}");
            }
            else
            {
                _logger.LogWarning("Failed to deserialize config data");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update configuration");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _statusReporter?.Dispose();
        _commandHandler?.Dispose();
        _client?.Dispose();
        _logger.LogInformation("RemoteControlService disposed");
    }
}
