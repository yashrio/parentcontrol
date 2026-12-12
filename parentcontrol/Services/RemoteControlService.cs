using Microsoft.Extensions.Logging;
using ParentControl.Client.Client.Services;
using ParentControl.Shared.Protocol;
using parentcontrol.Models;
using System.Text.Json;
using System.Timers;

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
    private readonly UpdateService? _updateService;
    private readonly InstalledAppCatalog _installedAppCatalog;
    private readonly RemoteLaunchService _remoteLaunchService;
    private readonly ILogger<RemoteControlService> _logger;
    private readonly string _deviceId;
    private readonly string _token;
    private readonly System.Timers.Timer _reconnectTimer;
    private readonly string _serverUrl;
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
        ILoggerFactory loggerFactory,
        UpdateService? updateService = null)
    {
        _deviceId = deviceId;
        _token = token;
        _serverUrl = serverUrl;
        _settingsService = settingsService;
        _monitorService = monitorService;
        _updateService = updateService;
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

            if (!connected)
            {
                // 连接断开，启动定时重连
                StartReconnectTimer();
            }
            else
            {
                // 连接成功，停止定时重连
                StopReconnectTimer();
            }
        };

        // 创建命令处理器
        _commandHandler = new CommandHandler(
            _client,
            onLockScreen: () => SystemActionService.LockScreen(),
            onShutdown: () => ShutdownEnforcementService.Demand(
                ShutdownEnforcementService.RemoteCommandKey,
                "家长远程关机"),
            onUpdateConfig: OnUpdateConfig,
            getUsageByDate: date => _settingsService.GetUsageByDate(date),
            loggerFactory.CreateLogger<ParentControl.Client.Client.Services.CommandHandler>(),
            launchApp: LaunchApp);

        // 开始菜单应用目录与远程启动
        _installedAppCatalog = new InstalledAppCatalog();
        _remoteLaunchService = new RemoteLaunchService(
            _installedAppCatalog,
            startInfo => System.Diagnostics.Process.Start(startInfo)?.Dispose(),
            () => _monitorService.IsSessionLocked,
            message => _logger.LogInformation("{LaunchMessage}", message));

        // 创建状态报告器
        _statusReporter = new StatusReporter(
            _client,
            deviceId,
            CreateDeviceStatus,
            loggerFactory.CreateLogger<ParentControl.Client.Client.Services.StatusReporter>());

        // 初始化重连定时器（每10秒尝试一次）
        _reconnectTimer = new System.Timers.Timer(10000);
        _reconnectTimer.Elapsed += async (s, e) => await AttemptReconnectAsync();
        _reconnectTimer.AutoReset = true;

        _logger.LogInformation("RemoteControlService initialized");
    }

    /// <summary>
    /// 启动重连定时器
    /// </summary>
    private void StartReconnectTimer()
    {
        if (!_reconnectTimer.Enabled)
        {
            _logger.LogInformation("Starting reconnect timer...");
            _reconnectTimer.Start();
        }
    }

    /// <summary>
    /// 停止重连定时器
    /// </summary>
    private void StopReconnectTimer()
    {
        if (_reconnectTimer.Enabled)
        {
            _logger.LogInformation("Stopping reconnect timer...");
            _reconnectTimer.Stop();
        }
    }

    /// <summary>
    /// 尝试重新连接
    /// </summary>
    private async Task AttemptReconnectAsync()
    {
        if (_client.IsConnected)
        {
            _logger.LogDebug("Already connected, skipping reconnect attempt");
            return;
        }

        try
        {
            _logger.LogInformation("Attempting to reconnect...");
            await _client.ConnectAsync();
            _logger.LogInformation("Reconnected successfully");
        }
        catch (Exception ex)
        {
            _logger.LogDebug($"Reconnect attempt failed: {ex.Message}");
            // 重连失败，继续等待下一次定时器触发
        }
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
            // 首次连接失败也启动重连定时器
            StartReconnectTimer();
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
            RemainingSeconds = _settingsService.GetRemainingSeconds(),

            // 配置摘要
            MaxDailyMinutes = _settingsService.Settings.MaxDailyMinutes,
            EnableDailyLimit = _settingsService.Settings.EnableDailyLimit,
            EnableTimeSlotLimit = _settingsService.Settings.EnableTimeSlotLimit,
            EnableAppBlocking = _settingsService.Settings.EnableAppBlocking,
            MonitorIntervalSeconds = _settingsService.Settings.MonitorIntervalSeconds,
            ActionOnTimeLimit = (RemoteActionType)_settingsService.Settings.ActionOnTimeLimit,
            TimeLimitWarningSeconds = _settingsService.Settings.TimeLimitWarningSeconds,
            TimeLimitActionDelaySeconds = _settingsService.Settings.TimeLimitActionDelaySeconds,
            IdleTimeoutSeconds = _settingsService.Settings.IdleTimeoutSeconds,
            TimeSlotsCount = _settingsService.Settings.AllowedTimeSlots.Count,
            BlockedAppsCount = _settingsService.Settings.BlockedApps.Count(a => a.IsEnabled),
            AllowedTimeSlots = _settingsService.Settings.AllowedTimeSlots.Select(ts => new TimeSlotInfo
            {
                StartTime = ts.StartTime.ToString("HH:mm"),
                EndTime = ts.EndTime.ToString("HH:mm"),
                DaysOfWeek = ts.DaysOfWeek,
                Description = ts.Description
            }).ToList(),
            BlockedApps = _settingsService.Settings.BlockedApps.Select(a => new BlockedAppInfo
            {
                Name = a.Name,
                ProcessName = a.ProcessName,
                ExecutablePath = a.ExecutablePath,
                IsEnabled = a.IsEnabled,
                BlockCount = a.BlockCount
            }).ToList(),

            // 应用使用统计（按前台时长排序，上报前30个应用）
            AppUsages = _settingsService.Usage.AppUsages
                .Select(a => new AppUsageInfo
                {
                    AppName = a.AppName,
                    ProcessName = a.ProcessName,
                    ExecutablePath = a.ExecutablePath,
                    TotalSeconds = a.TotalSeconds,
                    ForegroundSeconds = a.ForegroundSeconds,
                    BackgroundSeconds = a.BackgroundSeconds,
                    RunningSeconds = a.RunningSeconds,
                    IsActive = a.IsActive
                })
                .OrderByDescending(a => a.ForegroundSeconds)
                .ThenByDescending(a => a.TotalSeconds)
                .Take(30)
                .ToList(),

            // 版本信息
            Version = GetAppVersion(),

            // 场景模板信息
            ActiveScenarioId = _settingsService.Settings.ActiveScenarioId,
            ScenarioTemplates = _settingsService.Settings.ScenarioTemplates
                .Select(s => new ScenarioTemplateInfo
                {
                    Id = s.Id,
                    Name = s.Name,
                    Description = s.Description,
                    IsEnabled = s.IsEnabled,
                    MaxDailyMinutes = s.MaxDailyMinutes,
                    EnableDailyLimit = s.EnableDailyLimit,
                    EnableTimeSlotLimit = s.EnableTimeSlotLimit,
                    TimeSlotsCount = s.AllowedTimeSlots.Count,
                    BlockedAppsCount = s.BlockedApps.Count(a => a.IsEnabled),
                    AllowedTimeSlots = s.AllowedTimeSlots.Select(ts => new TimeSlotInfo
                    {
                        StartTime = ts.StartTime.ToString("HH:mm"),
                        EndTime = ts.EndTime.ToString("HH:mm"),
                        DaysOfWeek = ts.DaysOfWeek,
                        Description = ts.Description
                    }).ToList(),
                    BlockedApps = s.BlockedApps.Select(a => new BlockedAppInfo
                    {
                        Name = a.Name,
                        ProcessName = a.ProcessName,
                        ExecutablePath = a.ExecutablePath,
                        IsEnabled = a.IsEnabled,
                        EnableBlockTimeSlots = a.EnableBlockTimeSlots,
                        BlockTimeSlots = a.BlockTimeSlots.Select(ts => new TimeSlotInfo
                        {
                            StartTime = ts.StartTime.ToString("HH:mm"),
                            EndTime = ts.EndTime.ToString("HH:mm"),
                            DaysOfWeek = ts.DaysOfWeek,
                            Description = ts.Description
                        }).ToList(),
                        BlockCount = a.BlockCount
                    }).ToList(),
                    ActionOnTimeLimit = (int)s.ActionOnTimeLimit,
                    TimeLimitWarningSeconds = s.TimeLimitWarningSeconds,
                    TimeLimitActionDelaySeconds = s.TimeLimitActionDelaySeconds
                })
                .ToList(),

            // 定时关机信息
            EnableScheduledShutdown = _settingsService.Settings.EnableScheduledShutdown,
            ScheduledShutdownCount = _settingsService.Settings.ScheduledShutdowns.Count,
            ScheduledShutdownGraceSeconds = _settingsService.Settings.ScheduledShutdownGraceSeconds,
            ScheduledShutdowns = _settingsService.Settings.ScheduledShutdowns.Select(s => new ScheduledShutdownInfo
            {
                Time = s.Time,
                DaysOfWeek = s.DaysOfWeek,
                IsEnabled = s.IsEnabled,
                Description = s.Description
            }).ToList(),

            // 自动更新设置
            AutoCheckUpdate = _settingsService.Settings.AutoCheckUpdate,
            UpdateCheckIntervalMinutes = _settingsService.Settings.UpdateCheckIntervalMinutes,
            UpdateChannel = _settingsService.Settings.UpdateChannel,

            // 电脑上的应用列表（开始菜单），供网页远程启动。只上报编号、名称和分类。
            InstalledApps = _installedAppCatalog.GetEntries()
                .OrderBy(entry => entry.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .Select(entry => new InstalledAppInfo
                {
                    Id = entry.Id,
                    Name = entry.Name,
                    Category = entry.Category
                })
                .ToList()
        };

        return status;
    }

    /// <summary>
    /// 远程启动应用。指令只带应用编号，这里按本机扫描到的开始菜单列表找到并打开快捷方式。
    /// </summary>
    private ResponseMessage LaunchApp(string appId)
    {
        var result = _remoteLaunchService.Launch(appId);
        return new ResponseMessage
        {
            Success = result.Success,
            Message = result.Message
        };
    }

    /// <summary>
    /// 获取应用程序版本号
    /// </summary>
    private static string GetAppVersion()
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        var version = assembly.GetName().Version;
        return version?.ToString(3) ?? "1.0.0";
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
            bool hasAllowedTimeSlots = false;
            bool hasBlockedApps = false;
            bool hasScheduledShutdowns = false;
            bool hasAutoCheckUpdate = false;
            bool hasUpdateCheckIntervalMinutes = false;
            bool hasUpdateChannel = false;
            int suppliedTimeSlotsCount = -1;
            int suppliedBlockedAppsCount = -1;
            int suppliedScheduledShutdownCount = -1;

            // 处理场景激活命令
            if (config is System.Text.Json.JsonElement jsonElement)
            {
                var json = jsonElement.GetRawText();
                _logger.LogInformation($"Processing config: {json}");

                // 检查是否是场景激活命令
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                hasAllowedTimeSlots = doc.RootElement.TryGetProperty("allowedTimeSlots", out _);
                hasBlockedApps = doc.RootElement.TryGetProperty("blockedApps", out _);
                hasScheduledShutdowns = doc.RootElement.TryGetProperty("scheduledShutdowns", out _);
                hasAutoCheckUpdate = doc.RootElement.TryGetProperty("autoCheckUpdate", out _);
                hasUpdateCheckIntervalMinutes = doc.RootElement.TryGetProperty("updateCheckIntervalMinutes", out _);
                hasUpdateChannel = doc.RootElement.TryGetProperty("updateChannel", out _);
                if (doc.RootElement.TryGetProperty("timeSlotsCount", out var timeSlotsCountProp) &&
                    timeSlotsCountProp.ValueKind == System.Text.Json.JsonValueKind.Number)
                {
                    suppliedTimeSlotsCount = timeSlotsCountProp.GetInt32();
                }
                if (doc.RootElement.TryGetProperty("blockedAppsCount", out var blockedAppsCountProp) &&
                    blockedAppsCountProp.ValueKind == System.Text.Json.JsonValueKind.Number)
                {
                    suppliedBlockedAppsCount = blockedAppsCountProp.GetInt32();
                }
                if (doc.RootElement.TryGetProperty("scheduledShutdownCount", out var scheduledShutdownCountProp) &&
                    scheduledShutdownCountProp.ValueKind == System.Text.Json.JsonValueKind.Number)
                {
                    suppliedScheduledShutdownCount = scheduledShutdownCountProp.GetInt32();
                }
                if (doc.RootElement.TryGetProperty("type", out var typeProp))
                {
                    var configType = typeProp.GetString();
                    _logger.LogInformation($"Config type: {configType}");

                    if (configType == "resetLockState")
                    {
                        _logger.LogInformation("Detected resetLockState command");
                        _monitorService.ResetLockState();
                        return;
                    }

                    if (configType == "checkUpdate")
                    {
                        _logger.LogInformation("Detected checkUpdate command");
                        TriggerRemoteUpdateCheck();
                        return;
                    }

                    if (configType == "changePassword")
                    {
                        _logger.LogInformation("Detected changePassword command");
                        var currentPassword = doc.RootElement.TryGetProperty("currentPassword", out var currentProp)
                            ? currentProp.GetString() ?? string.Empty
                            : string.Empty;
                        var newPassword = doc.RootElement.TryGetProperty("newPassword", out var newProp)
                            ? newProp.GetString() ?? string.Empty
                            : string.Empty;

                        if (!_settingsService.VerifyPassword(currentPassword))
                        {
                            throw new InvalidOperationException("当前密码不正确");
                        }

                        if (newPassword.Length < 4)
                        {
                            throw new InvalidOperationException("新密码长度至少为4位");
                        }

                        _settingsService.SetPassword(newPassword);
                        _logger.LogInformation("Administrator password updated via remote control");
                        return;
                    }

                    if (configType == "activateScenario")
                    {
                        _logger.LogInformation("Detected activateScenario command");
                        if (doc.RootElement.TryGetProperty("scenarioId", out var scenarioIdProp))
                        {
                            var scenarioId = scenarioIdProp.GetString();
                            _logger.LogInformation($"Activating scenario: {scenarioId ?? "(default)"}");
                            _settingsService.ActivateScenario(scenarioId);
                            _logger.LogInformation($"Scenario activated successfully: {(scenarioId ?? "default")}");
                            return;
                        }
                        else
                        {
                            _logger.LogWarning("activateScenario command received but scenarioId property not found");
                        }
                    }

                    // 处理添加场景命令
                    if (configType == "addScenario")
                    {
                        _logger.LogInformation("Detected addScenario command");
                        if (doc.RootElement.TryGetProperty("scenario", out var scenarioProp))
                        {
                            var scenario = System.Text.Json.JsonSerializer.Deserialize<ScenarioTemplate>(scenarioProp.GetRawText(), new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            });
                            if (scenario != null)
                            {
                                scenario.Id = Guid.NewGuid().ToString();
                                SettingsNormalizer.NormalizeScenario(scenario);
                                _settingsService.AddScenario(scenario);
                                _logger.LogInformation($"Scenario added: {scenario.Name} (ID: {scenario.Id})");
                                return;
                            }
                        }
                        _logger.LogWarning("addScenario command failed");
                        return;
                    }

                    // 处理更新场景命令
                    if (configType == "updateScenario")
                    {
                        _logger.LogInformation("Detected updateScenario command");
                        if (doc.RootElement.TryGetProperty("scenario", out var updateScenarioProp))
                        {
                            var scenario = System.Text.Json.JsonSerializer.Deserialize<ScenarioTemplate>(updateScenarioProp.GetRawText(), new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            });
                            if (scenario != null)
                            {
                                SettingsNormalizer.NormalizeScenario(scenario);
                                _settingsService.UpdateScenario(scenario);
                                _logger.LogInformation($"Scenario updated: {scenario.Name} (ID: {scenario.Id})");
                                return;
                            }
                        }
                        _logger.LogWarning("updateScenario command failed");
                        return;
                    }

                    // 处理删除场景命令
                    if (configType == "deleteScenario")
                    {
                        _logger.LogInformation("Detected deleteScenario command");
                        if (doc.RootElement.TryGetProperty("scenarioId", out var deleteScenarioIdProp))
                        {
                            var scenarioId = deleteScenarioIdProp.GetString();
                            if (!string.IsNullOrEmpty(scenarioId))
                            {
                                _settingsService.DeleteScenario(scenarioId);
                                _logger.LogInformation($"Scenario deleted: {scenarioId}");
                                return;
                            }
                        }
                        _logger.LogWarning("deleteScenario command failed");
                        return;
                    }
                }
            }

            AppSettings? newSettings = null;

            // 处理不同类型的配置数据
            if (config is AppSettings settings)
            {
                newSettings = settings;
            }
            else if (config is System.Text.Json.JsonElement jsonElement2)
            {
                // 从 JsonElement 反序列化为 AppSettings
                _logger.LogInformation($"Config is JsonElement, raw text: {jsonElement2.GetRawText()}");
                newSettings = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(jsonElement2.GetRawText(), new JsonSerializerOptions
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
                SettingsNormalizer.NormalizeSettings(newSettings);
                _logger.LogInformation($"Deserialized settings: MaxDailyMinutes={newSettings.MaxDailyMinutes}, MonitorIntervalSeconds={newSettings.MonitorIntervalSeconds}");

                // 更新设置
                _settingsService.Settings.MaxDailyMinutes = newSettings.MaxDailyMinutes;
                _settingsService.Settings.EnableDailyLimit = newSettings.EnableDailyLimit;
                _settingsService.Settings.EnableTimeSlotLimit = newSettings.EnableTimeSlotLimit;
                _settingsService.Settings.EnableAppBlocking = newSettings.EnableAppBlocking;
                _settingsService.Settings.ActionOnTimeLimit = newSettings.ActionOnTimeLimit;
                _settingsService.Settings.TimeLimitWarningSeconds = newSettings.TimeLimitWarningSeconds;
                _settingsService.Settings.TimeLimitActionDelaySeconds = newSettings.TimeLimitActionDelaySeconds;
                _settingsService.Settings.IdleTimeoutSeconds = newSettings.IdleTimeoutSeconds;
                _settingsService.Settings.MonitorIntervalSeconds = newSettings.MonitorIntervalSeconds;
                _settingsService.Settings.EnableScheduledShutdown = newSettings.EnableScheduledShutdown;
                _settingsService.Settings.ScheduledShutdownGraceSeconds = newSettings.ScheduledShutdownGraceSeconds;

                if (hasAutoCheckUpdate)
                {
                    _settingsService.Settings.AutoCheckUpdate = newSettings.AutoCheckUpdate;
                }
                if (hasUpdateCheckIntervalMinutes)
                {
                    _settingsService.Settings.UpdateCheckIntervalMinutes = newSettings.UpdateCheckIntervalMinutes;
                }
                if (hasUpdateChannel)
                {
                    _settingsService.Settings.UpdateChannel = newSettings.UpdateChannel;
                }

                _logger.LogInformation($"Settings updated in memory: MonitorIntervalSeconds={_settingsService.Settings.MonitorIntervalSeconds}");

                // H5 sends complete collections. An explicitly sent empty list clears
                // the PC list; an omitted property preserves legacy-client behavior.
                if (hasAllowedTimeSlots &&
                    (newSettings.AllowedTimeSlots.Count > 0 || suppliedTimeSlotsCount == 0))
                {
                    _settingsService.Settings.AllowedTimeSlots.Clear();
                    foreach (var slot in newSettings.AllowedTimeSlots)
                    {
                        _settingsService.Settings.AllowedTimeSlots.Add(slot);
                    }
                }

                if (hasBlockedApps &&
                    (newSettings.BlockedApps.Count > 0 || suppliedBlockedAppsCount == 0))
                {
                    _settingsService.Settings.BlockedApps.Clear();
                    foreach (var app in newSettings.BlockedApps)
                    {
                        _settingsService.Settings.BlockedApps.Add(app);
                    }
                }

                if (hasScheduledShutdowns &&
                    (newSettings.ScheduledShutdowns.Count > 0 || suppliedScheduledShutdownCount == 0))
                {
                    _settingsService.Settings.ScheduledShutdowns.Clear();
                    foreach (var item in newSettings.ScheduledShutdowns)
                    {
                        _settingsService.Settings.ScheduledShutdowns.Add(item);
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

    private void TriggerRemoteUpdateCheck()
    {
        if (_updateService == null)
        {
            _logger.LogWarning("UpdateService is not available for remote update check");
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var versionInfo = await _updateService.CheckForUpdateAsync();
                _settingsService.Settings.LastUpdateCheck = DateTime.Now;

                if (versionInfo != null &&
                    versionInfo.Version != _settingsService.Settings.SkippedVersion)
                {
                    var downloadedPath = await _updateService.DownloadUpdateSilentAsync(versionInfo);
                    if (!string.IsNullOrEmpty(downloadedPath))
                    {
                        _settingsService.Settings.HasPendingUpdate = true;
                        _settingsService.Settings.DownloadedVersion = versionInfo.Version;
                        _settingsService.Settings.UpdateFilePath = downloadedPath;
                    }
                }

                _settingsService.SaveSettings();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Remote update check failed");
            }
        });
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _reconnectTimer?.Stop();
        _reconnectTimer?.Dispose();
        _statusReporter?.Dispose();
        _commandHandler?.Dispose();
        _client?.Dispose();
        _logger.LogInformation("RemoteControlService disposed");
    }
}
