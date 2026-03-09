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
    /// 应用程序的主入口点
    /// </summary>
    [STAThread]
    static void Main()
    {
        // 检查是否已有实例运行
        _mutex = new System.Threading.Mutex(true, MutexName, out bool createdNew);
        
        if (!createdNew)
        {
            // 已有实例运行，直接退出
            return;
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
            var logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ParentControl",
                "logs");
            if (!Directory.Exists(logDir))
            {
                Directory.CreateDirectory(logDir);
            }
            var logFile = Path.Combine(logDir, $"parentcontrol-{DateTime.Now:yyyyMMdd}.log");

            using var loggerFactory = LoggerFactory.Create(builder =>
            {
                builder.AddConfiguration(configuration.GetSection("Logging"));
                builder.AddConsole();
                builder.AddProvider(new FileLoggerProvider(logFile));
                builder.SetMinimumLevel(LogLevel.Information);
            });

            var logger = loggerFactory.CreateLogger("Program");

            // 初始化服务
            var settingsService = new SettingsService();
            var appTrackerService = new AppTrackerService(settingsService);
            var monitorService = new MonitorService(settingsService, appTrackerService);

            // 初始化远程控制服务
            RemoteControlService? remoteControlService = null;
            var remoteControlSettings = new RemoteControlSettings();
            configuration.GetSection("RemoteControl").Bind(remoteControlSettings);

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
                        loggerFactory);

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
            Application.Run(new MainForm(settingsService, monitorService, remoteControlService));
        }
        finally
        {
            // 释放 Mutex
            _mutex?.ReleaseMutex();
            _mutex?.Dispose();
        }
    }
}
