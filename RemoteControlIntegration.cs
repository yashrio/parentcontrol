using ParentControl.Services;
using ParentControl.Client.Client.Services;
using ParentControl.Shared.Auth;
using ParentControl.Shared.Protocol;
using Microsoft.Extensions.Logging;

namespace ParentControl;

/// <summary>
/// 远程控制服务集成示例
/// </summary>
public class RemoteControlIntegration
{
    private readonly SettingsService _settingsService;
    private readonly MonitorService _monitorService;
    private readonly SystemActionService _systemActionService;
    private readonly ILogger<RemoteControlIntegration> _logger;
    
    private RemoteControlClient? _client;
    private CommandHandler? _commandHandler;
    private StatusReporter? _statusReporter;
    private string? _deviceId;
    private string? _token;

    public RemoteControlIntegration(
        SettingsService settingsService,
        MonitorService monitorService,
        SystemActionService systemActionService,
        ILogger<RemoteControlIntegration> logger)
    {
        _settingsService = settingsService;
        _monitorService = monitorService;
        _systemActionService = systemActionService;
        _logger = logger;
    }

    /// <summary>
    /// 初始化远程控制服务
    /// </summary>
    public async Task InitializeAsync(string serverUrl)
    {
        try
        {
            // 生成或加载设备 ID
            _deviceId = LoadOrGenerateDeviceId();
            _token = TokenService.GenerateToken(_deviceId);

            // 创建 WebSocket 客户端
            var loggerFactory = LoggerFactory.Create(builder =>
            {
                builder.AddConsole();
                builder.SetMinimumLevel(LogLevel.Information);
            });

            var clientLogger = loggerFactory.CreateLogger<RemoteControlClient>();
            _client = new RemoteControlClient(serverUrl, _deviceId!, _token!, clientLogger);

            // 连接服务器
            await _client.ConnectAsync();
            _logger.LogInformation($"Remote control client connected to {serverUrl}");

            // 创建命令处理器
            var commandLogger = loggerFactory.CreateLogger<CommandHandler>();
            _commandHandler = new CommandHandler(
                _client,
                onLockScreen: HandleLockScreen,
                onShutdown: HandleShutdown,
                onUpdateConfig: HandleUpdateConfig,
                commandLogger);

            // 创建状态报告器
            var statusLogger = loggerFactory.CreateLogger<StatusReporter>();
            _statusReporter = new StatusReporter(
                _client,
                _deviceId!,
                CreateDeviceStatus,
                statusLogger);

            _logger.LogInformation("Remote control integration initialized successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize remote control integration");
            throw;
        }
    }

    /// <summary>
    /// 加载或生成设备 ID
    /// </summary>
    private string LoadOrGenerateDeviceId()
    {
        // TODO: 从配置文件或注册表加载保存的设备 ID
        var savedDeviceId = LoadDeviceIdFromStorage();
        
        if (!string.IsNullOrEmpty(savedDeviceId))
        {
            return savedDeviceId;
        }

        // 生成新的设备 ID
        var newDeviceId = TokenService.GenerateDeviceId();
        SaveDeviceIdToStorage(newDeviceId);
        return newDeviceId;
    }

    /// <summary>
    /// 从存储加载设备 ID
    /// </summary>
    private string? LoadDeviceIdFromStorage()
    {
        // TODO: 实现从配置文件、注册表或数据库加载
        // 示例：从 SettingsService 读取
        var settings = _settingsService.GetCurrentSettings();
        return settings.RemoteControlDeviceId;
    }

    /// <summary>
    /// 保存设备 ID 到存储
    /// </summary>
    private void SaveDeviceIdToStorage(string deviceId)
    {
        // TODO: 实现保存到配置文件、注册表或数据库
        // 示例：通过 SettingsService 保存
        var settings = _settingsService.GetCurrentSettings();
        settings.RemoteControlDeviceId = deviceId;
        _settingsService.SaveSettings(settings);
    }

    /// <summary>
    /// 创建设备状态对象
    /// </summary>
    private DeviceStatus CreateDeviceStatus()
    {
        var settings = _settingsService.GetCurrentSettings();
        var dailyUsage = _settingsService.GetTodayUsage();

        return new DeviceStatus
        {
            DeviceId = _deviceId!,
            IsOnline = true,
            IsLocked = _monitorService.IsLocked,
            LastSeen = DateTime.UtcNow,
            UsageSeconds = (int)dailyUsage.TotalSeconds,
            RemainingSeconds = CalculateRemainingSeconds(settings, dailyUsage),
            SessionStartTime = _monitorService.SessionStartTime,
            BlockCount = dailyUsage.BlockCount,

            // 配置摘要
            MaxDailyMinutes = settings.MaxDailyMinutes,
            EnableDailyLimit = settings.EnableDailyLimit,
            EnableTimeSlotLimit = settings.EnableTimeSlotLimit,
            EnableAppBlocking = settings.EnableAppBlocking,
            MonitorIntervalSeconds = settings.MonitorIntervalSeconds,
            ActionOnTimeLimit = settings.ActionOnTimeLimit,
            TimeLimitWarningSeconds = settings.TimeLimitWarningSeconds,
            TimeSlotsCount = settings.TimeSlots.Count,
            BlockedAppsCount = settings.BlockedApps.Count
        };
    }

    /// <summary>
    /// 计算剩余时间
    /// </summary>
    private int CalculateRemainingSeconds(AppSettings settings, DailyUsageRecord dailyUsage)
    {
        if (!settings.EnableDailyLimit)
        {
            return int.MaxValue;
        }

        var totalLimitSeconds = settings.MaxDailyMinutes * 60;
        var remaining = totalLimitSeconds - (int)dailyUsage.TotalSeconds;
        return Math.Max(0, remaining);
    }

    /// <summary>
    /// 处理锁屏命令
    /// </summary>
    private void HandleLockScreen()
    {
        _logger.LogInformation("Executing remote lock screen command");
        _systemActionService.LockScreen();
    }

    /// <summary>
    /// 处理关机命令
    /// </summary>
    private void HandleShutdown()
    {
        _logger.LogInformation("Executing remote shutdown command");
        _systemActionService.Shutdown();
    }

    /// <summary>
    /// 处理配置更新命令
    /// </summary>
    private void HandleUpdateConfig(object configData)
    {
        _logger.LogInformation("Executing remote config update command");

        try
        {
            // TODO: 解析并应用配置更新
            // 示例：将配置对象转换为 AppSettings 并保存
            if (configData is Dictionary<string, object> configDict)
            {
                var currentSettings = _settingsService.GetCurrentSettings();

                // 更新配置字段
                if (configDict.TryGetValue("maxDailyMinutes", out var maxDailyMinutes))
                {
                    currentSettings.MaxDailyMinutes = Convert.ToInt32(maxDailyMinutes);
                }

                if (configDict.TryGetValue("enableDailyLimit", out var enableDailyLimit))
                {
                    currentSettings.EnableDailyLimit = Convert.ToBoolean(enableDailyLimit);
                }

                if (configDict.TryGetValue("monitorIntervalSeconds", out var monitorInterval))
                {
                    currentSettings.MonitorIntervalSeconds = Convert.ToInt32(monitorInterval);
                }

                // 保存配置
                _settingsService.SaveSettings(currentSettings);

                // 重新加载监控服务
                _monitorService.Stop();
                _monitorService.Start();

                _logger.LogInformation("Configuration updated successfully");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update configuration");
        }
    }

    /// <summary>
    /// 停止远程控制服务
    /// </summary>
    public void Stop()
    {
        _logger.LogInformation("Stopping remote control integration");

        _commandHandler?.Dispose();
        _statusReporter?.Dispose();
        _client?.Dispose();

        _logger.LogInformation("Remote control integration stopped");
    }
}

/// <summary>
/// 扩展 AppSettings 以支持远程控制
/// </summary>
public static class AppSettingsExtensions
{
    public static string RemoteControlDeviceId { get; set; } = string.Empty;
}
