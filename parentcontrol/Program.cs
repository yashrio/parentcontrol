using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using parentcontrol.Models;
using parentcontrol.Services;
using ParentControl.Shared.Auth;

namespace parentcontrol;

internal static class Program
{
    private const string MutexName = "Global\\ParentControlApp";
    private static System.Threading.Mutex? _mutex;

    /// <summary>
    /// 启动前应用已下载好的更新：成功后当前进程直接退出，由新版本接着运行。
    /// </summary>
    private static void TryApplyPendingUpdateAtStartup()
    {
        try
        {
            using var loggerFactory = LoggerFactory.Create(builder =>
            {
                builder.AddProvider(new FileLoggerProvider(GetLogFilePath()));
                builder.SetMinimumLevel(LogLevel.Information);
            });
            var logger = loggerFactory.CreateLogger<PendingUpdateApplier>();

            var applier = new PendingUpdateApplier(
                log: message => logger.LogInformation("{UpdateMessage}", message));
            var result = applier.TryApply(out var detail);

            if (result == PendingUpdateApplyResult.Applied)
            {
                Environment.Exit(0);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to apply pending update at startup: {ex.Message}");
        }
    }

    /// <summary>
    /// 客户端日志文件路径（每天一个文件）
    /// </summary>
    private static string GetLogFilePath()
    {
        var logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ParentControl",
            "logs");
        if (!Directory.Exists(logDir))
        {
            Directory.CreateDirectory(logDir);
        }
        return Path.Combine(logDir, $"parentcontrol-{DateTime.Now:yyyyMMdd}.log");
    }

    /// <summary>
    /// 应用程序的主入口点
    /// </summary>
    [STAThread]
    static void Main()
    {
        // 首先检查是否有待安装的更新，尝试在启动前应用
        TryApplyPendingUpdateAtStartup();

        // 检查是否已有实例运行。更新交接时（旧版本正在退出、新版本刚被启动），新进程
        // 可能比旧进程的退出早到一点点：这里多等一会儿再放弃，免得新版本被当成重复实例
        // 直接退出、结果谁都没在运行，用户只能重启电脑才能用上新版本。
        var mutexWaitStarted = DateTime.UtcNow;
        while (true)
        {
            _mutex = new System.Threading.Mutex(true, MutexName, out bool createdNew);
            if (createdNew)
            {
                break;
            }

            _mutex.Dispose();

            if ((DateTime.UtcNow - mutexWaitStarted).TotalSeconds >= 15)
            {
                // 等了很久还是有别的实例在运行：确实已有实例，直接退出
                System.Diagnostics.Debug.WriteLine("Another ParentControl instance is running; exiting.");
                return;
            }

            System.Threading.Thread.Sleep(250);
        }
        try
        {
            // 设置高 DPI 支持
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 加载配置
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppDomain.CurrentDomain.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
                .Build();

            // 配置日志输出到文件
            using var loggerFactory = LoggerFactory.Create(builder =>
            {
                builder.AddConfiguration(configuration.GetSection("Logging"));
                builder.AddConsole();
                builder.AddProvider(new FileLoggerProvider(GetLogFilePath()));
                builder.SetMinimumLevel(LogLevel.Information);
            });

            var logger = loggerFactory.CreateLogger("Program");
            ShutdownEnforcementService.Logger = loggerFactory.CreateLogger<ShutdownSupervisor>();

            // 初始化服务
            var settingsService = new SettingsService();
            var appTrackerService = new AppTrackerService(settingsService);
            var monitorService = new MonitorService(settingsService, appTrackerService);

            // 初始化更新服务
            UpdateService? updateService = null;
            var remoteControlSettings = new RemoteControlSettings();
            configuration.GetSection("RemoteControl").Bind(remoteControlSettings);

            try
            {
                updateService = new UpdateService(loggerFactory.CreateLogger<UpdateService>());
                if (!string.IsNullOrEmpty(remoteControlSettings.ServerUrl))
                {
                    // 从 WebSocket URL 提取基础 URL
                    var baseUrl = remoteControlSettings.ServerUrl
                        .Replace("ws://", "http://")
                        .Replace("wss://", "https://")
                        .Replace(":5505/ws", ":5505")
                        .Replace("/ws", "");
                    updateService.SetServerUrl(baseUrl);
                }
                else
                {
                    updateService.SetServerUrl("http://localhost:5505");
                }

                // 启动时始终检查更新（后台执行，不阻塞 UI）
                if (settingsService.Settings.AutoCheckUpdate)
                {
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            // 更新包已经装好或丢失时，设置里的“待安装”状态要跟着清掉
                            if (settingsService.Settings.HasPendingUpdate && updateService.GetPendingUpdate() is null)
                            {
                                settingsService.Settings.HasPendingUpdate = false;
                                settingsService.SaveSettings();
                            }

                            var versionInfo = await updateService.CheckForUpdateAsync();

                            if (versionInfo != null &&
                                versionInfo.Version != settingsService.Settings.SkippedVersion)
                            {
                                // 更新最后检查时间
                                settingsService.Settings.LastUpdateCheck = DateTime.Now;
                                settingsService.SaveSettings();

                                logger.LogInformation("Update available: {Version}, starting silent download", versionInfo.Version);

                                // 静默下载更新到共享目录
                                var downloadedPath = await updateService.DownloadUpdateSilentAsync(versionInfo);

                                if (!string.IsNullOrEmpty(downloadedPath))
                                {
                                    settingsService.Settings.HasPendingUpdate = true;
                                    settingsService.Settings.DownloadedVersion = versionInfo.Version;
                                    settingsService.Settings.UpdateFilePath = downloadedPath;
                                    settingsService.SaveSettings();

                                    logger.LogInformation("Update {Version} silently downloaded to {Path}",
                                        versionInfo.Version, downloadedPath);
                                }
                            }
                            else
                            {
                                // 更新最后检查时间
                                settingsService.Settings.LastUpdateCheck = DateTime.Now;
                                settingsService.SaveSettings();
                            }
                        }
                        catch (Exception ex)
                        {
                            logger.LogError(ex, "Failed to check for updates during startup");
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to initialize update service");
            }

            // 初始化远程控制服务
            RemoteControlService? remoteControlService = null;

            // 如果配置文件中未设置，则使用 MachineName 和生成 Token
            if (string.IsNullOrEmpty(remoteControlSettings.DeviceId))
            {
                remoteControlSettings.DeviceId = Environment.MachineName;
                logger.LogInformation($"DeviceId not configured, using MachineName: {remoteControlSettings.DeviceId}");
            }

            if (string.IsNullOrEmpty(remoteControlSettings.Token))
            {
                remoteControlSettings.Token = TokenService.GenerateToken(remoteControlSettings.DeviceId);
                logger.LogInformation($"Token not configured, generated new token for device: {remoteControlSettings.DeviceId}");
            }

            if (string.IsNullOrEmpty(remoteControlSettings.ServerUrl))
            {
                remoteControlSettings.ServerUrl = "ws://localhost:5505";
                logger.LogInformation($"ServerUrl not configured, using default: {remoteControlSettings.ServerUrl}");
            }

            if (remoteControlSettings.AutoConnect && !string.IsNullOrEmpty(remoteControlSettings.ServerUrl))
            {
                try
                {
                    remoteControlService = new RemoteControlService(
                        remoteControlSettings.ServerUrl,
                        remoteControlSettings.DeviceId,
                        remoteControlSettings.Token,
                        settingsService,
                        monitorService,
                        loggerFactory,
                        updateService);

                    // 在后台连接
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await remoteControlService.ConnectAsync();
                            logger.LogInformation("Remote control connected successfully");
                        }
                        catch (Exception ex)
                        {
                            logger.LogError(ex, "Failed to connect to remote control server");
                        }
                    });
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to initialize remote control service");
                }
            }

            // 运行主窗体
            Application.Run(new MainForm(settingsService, monitorService, remoteControlService, updateService));
        }
        finally
        {
            // 释放 Mutex
            _mutex?.ReleaseMutex();
            _mutex?.Dispose();
        }
    }
}
