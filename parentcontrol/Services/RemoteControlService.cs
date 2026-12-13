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
    private readonly ScreenViewService _screenViewService;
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
            onUpdateConfig: OnUpdateConfigAsync,
            getUsageByDate: date => _settingsService.GetUsageByDate(date),
            loggerFactory.CreateLogger<ParentControl.Client.Client.Services.CommandHandler>(),
            launchApp: LaunchApp,
            captureScreen: CaptureScreen,
            onRestart: () => ShutdownEnforcementService.DemandRestart("家长远程重启"));

        // 开始菜单应用目录与远程启动
        _installedAppCatalog = new InstalledAppCatalog();
        _remoteLaunchService = new RemoteLaunchService(
            _installedAppCatalog,
            startInfo => System.Diagnostics.Process.Start(startInfo)?.Dispose(),
            () => _monitorService.IsSessionLocked,
            message => _logger.LogInformation("{LaunchMessage}", message));

        // 远程查看屏幕：先由家长输入管理员密码取得授权，之后按请求截图
        _screenViewService = new ScreenViewService(() => ScreenCapture.CapturePrimaryScreen());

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
                .ToList(),

            // 本机支持的功能。旧版客户端没有这个字段，网页据此隐藏它不支持的按钮。
            Capabilities = new List<string> { "typedCommands", "remoteLaunch", "screenView", "restart" },

            // 更新状态：已下载、等待电脑下次启动时安装的版本，以及最近一次检查或下载失败的原因
            PendingUpdateVersion = _updateService?.GetPendingUpdate()?.Version,
            LastUpdateError = _updateService?.LastCheckError ?? _updateService?.LastDownloadError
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
    /// 截取屏幕并回传给请求方。只有已通过管理员密码验证的请求方才能拿到画面。
    /// </summary>
    private ParentControl.Shared.Protocol.Message CaptureScreen(string requesterDeviceId)
    {
        if (!_settingsService.Settings.AllowRemoteScreenView)
        {
            return ScreenViewRefused("电脑端已关闭屏幕查看");
        }

        if (!_screenViewService.IsAuthorized(requesterDeviceId))
        {
            return ScreenViewRefused("请先输入管理员密码开始查看");
        }

        if (_monitorService.IsSessionLocked)
        {
            return ScreenViewRefused("电脑当前处于锁屏状态，无法查看屏幕");
        }

        ScreenCaptureOutcome outcome;
        try
        {
            outcome = _screenViewService.TryCapture(requesterDeviceId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to capture screen");
            return ScreenViewRefused($"无法截取屏幕画面：{ex.Message}");
        }

        return outcome.Status switch
        {
            // 类型必须带上：服务端按类型转发，没带类型的消息会被当成心跳丢掉
            ScreenCaptureStatus.Captured => new ScreenFrameMessage
            {
                Type = MessageType.ScreenFrame,
                ImageBase64 = Convert.ToBase64String(outcome.Image!.Jpeg),
                Width = outcome.Image.Width,
                Height = outcome.Image.Height,
                CapturedAtUtc = DateTime.UtcNow
            },
            ScreenCaptureStatus.TooFrequent => ScreenViewRefused("请求太频繁，请稍后再试"),
            _ => ScreenViewRefused("请先输入管理员密码开始查看")
        };
    }

    private static ResponseMessage ScreenViewRefused(string message) => new()
    {
        Type = MessageType.Response,
        Success = false,
        Message = message
    };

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
    /// 更新配置。返回值会作为执行结果回给请求方；返回 null 时回通用的“已执行”。
    /// </summary>
    private async Task<string?> OnUpdateConfigAsync(object config)
    {
        try
        {
            _logger.LogInformation($"Updating configuration... ({config.GetType().Name})");
            // 指令内容可能带密码，这里只记长度，不记原文。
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
                _logger.LogInformation($"Processing config: {json.Length} chars");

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

                    // 带 type 的指令必须是已登记的类型：落到下面的“应用配置”会用一整套默认值
                    // 覆盖这台电脑现有的限制设置。
                    if (!TypedCommands.IsKnown(configType))
                    {
                        _logger.LogWarning($"Rejected unknown typed command: {configType}");
                        throw new InvalidOperationException($"电脑端不支持该指令（{configType}），请升级电脑端客户端");
                    }

                    if (configType == "resetLockState")
                    {
                        _logger.LogInformation("Detected resetLockState command");
                        _monitorService.ResetLockState();
                        return null;
                    }

                    if (configType == "checkUpdate")
                    {
                        _logger.LogInformation("Detected checkUpdate command");
                        return await CheckForUpdateRemotelyAsync();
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
                        return null;
                    }

                    if (configType == "startScreenView")
                    {
                        _logger.LogInformation("Detected startScreenView command");
                        if (!_settingsService.Settings.AllowRemoteScreenView)
                        {
                            throw new InvalidOperationException("电脑端已关闭屏幕查看");
                        }

                        var requesterDeviceId = ReadStringProperty(doc.RootElement, "requesterDeviceId");
                        if (!_settingsService.VerifyPassword(ReadStringProperty(doc.RootElement, "currentPassword")))
                        {
                            throw new InvalidOperationException("当前密码不正确");
                        }

                        if (!_screenViewService.Authorize(requesterDeviceId))
                        {
                            throw new InvalidOperationException("指令缺少请求方信息，无法授权");
                        }

                        _logger.LogInformation("Screen view authorized");
                        return null;
                    }

                    if (configType == "stopScreenView")
                    {
                        _logger.LogInformation("Detected stopScreenView command");
                        _screenViewService.Revoke(ReadStringProperty(doc.RootElement, "requesterDeviceId"));
                        return null;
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
                            return null;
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
                                return null;
                            }
                        }
                        _logger.LogWarning("addScenario command failed");
                        return null;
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
                                return null;
                            }
                        }
                        _logger.LogWarning("updateScenario command failed");
                        return null;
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
                                return null;
                            }
                        }
                        _logger.LogWarning("deleteScenario command failed");
                        return null;
                    }

                    // 带 type 却不是已知指令：绝不能落到下面的“应用配置”，
                    // 否则会用一整套默认值覆盖这台电脑现有的限制设置。
                    _logger.LogWarning($"Unknown typed command: {configType}");
                    throw new InvalidOperationException($"电脑端不支持该指令（{configType}），请升级电脑端客户端");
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
                _logger.LogInformation($"Config is JsonElement, {jsonElement2.GetRawText().Length} chars");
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
                _logger.LogInformation($"Serialized config to JSON: {json.Length} chars");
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

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update configuration");
            // 继续向上抛：上层会把失败原因回给请求方，而不是回“已执行”。
            throw;
        }
    }

    /// <summary>
    /// 家长在网页上点了“立即检查更新”：当场检查，并把真实结果回给网页。
    /// 需要下载时在后台进行，不拖延回复。
    /// </summary>
    private async Task<string> CheckForUpdateRemotelyAsync()
    {
        if (_updateService == null)
        {
            return "这台电脑的客户端没有启用更新服务";
        }

        SyncPendingUpdateSettings();
        var versionInfo = await _updateService.CheckForUpdateAsync();
        _settingsService.Settings.LastUpdateCheck = DateTime.Now;

        if (versionInfo == null)
        {
            var message = string.IsNullOrEmpty(_updateService.LastCheckError)
                ? $"已是最新版本（当前 {UpdateService.CurrentVersionString}）"
                : $"检查更新失败：{_updateService.LastCheckError}";
            _settingsService.SaveSettings();
            return message;
        }

        if (versionInfo.Version == _settingsService.Settings.SkippedVersion)
        {
            _settingsService.SaveSettings();
            return $"发现新版本 {versionInfo.Version}，但之前已选择跳过";
        }

        var pending = _updateService.GetPendingUpdate();
        if (pending is not null &&
            string.Equals(pending.Version, versionInfo.Version, StringComparison.OrdinalIgnoreCase))
        {
            RecordPendingUpdate(pending.Version, pending.FilePath);
            _settingsService.SaveSettings();
            return $"新版本 {versionInfo.Version} 已下载完成，电脑下次启动时自动完成升级";
        }

        _settingsService.SaveSettings();
        _ = DownloadUpdateInBackgroundAsync(versionInfo);
        return $"发现新版本 {versionInfo.Version}（{UpdateService.FormatFileSize(versionInfo.FileSize)}），" +
               "正在后台下载，下载完成后电脑下次启动时自动完成升级";
    }

    private async Task DownloadUpdateInBackgroundAsync(VersionInfo versionInfo)
    {
        try
        {
            var downloadedPath = await _updateService!.DownloadUpdateSilentAsync(versionInfo);
            if (!string.IsNullOrEmpty(downloadedPath))
            {
                RecordPendingUpdate(versionInfo.Version, downloadedPath);
                _logger.LogInformation("Update {Version} downloaded, it will be installed at next start", versionInfo.Version);
            }
            else
            {
                _logger.LogWarning("Update {Version} was not downloaded: {Error}",
                    versionInfo.Version, _updateService.LastDownloadError);
                SyncPendingUpdateSettings();
            }

            _settingsService.SaveSettings();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Background update download failed");
        }
    }

    private void RecordPendingUpdate(string version, string filePath)
    {
        _settingsService.Settings.HasPendingUpdate = true;
        _settingsService.Settings.DownloadedVersion = version;
        _settingsService.Settings.UpdateFilePath = filePath;
    }

    /// <summary>
    /// 设置里记着“有待安装的更新”，但更新包已经不在了（比如已经装好）：把设置纠正过来。
    /// </summary>
    private void SyncPendingUpdateSettings()
    {
        if (_settingsService.Settings.HasPendingUpdate && _updateService?.GetPendingUpdate() is null)
        {
            _settingsService.Settings.HasPendingUpdate = false;
            _settingsService.SaveSettings();
        }
    }

    /// <summary>
    /// 读取 JSON 对象里的字符串属性；不存在或不是字符串时返回空字符串。
    /// </summary>
    private static string ReadStringProperty(System.Text.Json.JsonElement element, string name) =>
        element.ValueKind == System.Text.Json.JsonValueKind.Object
        && element.TryGetProperty(name, out var property)
        && property.ValueKind == System.Text.Json.JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;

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
