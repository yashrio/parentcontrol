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
    /// 尝试在启动前应用待安装的更新
    /// </summary>
    private static void TryApplyPendingUpdateAtStartup()
    {
        try
        {
            var sharedUpdateDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "ParentControl", "Updates");
            var flagFilePath = Path.Combine(sharedUpdateDir, "update.pending");

            if (!File.Exists(flagFilePath))
                return;

            // 读取更新信息
            string? updateFilePath = null;
            string? targetVersion = null;
            try
            {
                var json = File.ReadAllText(flagFilePath);
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("updateFilePath", out var pathProp))
                    updateFilePath = pathProp.GetString();
                if (doc.RootElement.TryGetProperty("version", out var versionProp))
                    targetVersion = versionProp.GetString();
            }
            catch { return; }

            if (string.IsNullOrEmpty(updateFilePath) || !File.Exists(updateFilePath))
            {
                // 清理无效的标记文件
                try { File.Delete(flagFilePath); } catch { }
                return;
            }

            // 获取当前 exe 路径
            var currentExePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(currentExePath))
                return;

            // 尝试替换文件（使用重命名方案，因为运行中的exe无法直接删除）
            string? backupPath = null;
            try
            {
                var currentExeDir = Path.GetDirectoryName(currentExePath) ?? string.Empty;
                var currentExeName = Path.GetFileName(currentExePath);
                backupPath = Path.Combine(currentExeDir, $"{currentExeName}.old");
                var stagedPath = Path.Combine(currentExeDir, $"{currentExeName}.new");
                var updateFileSize = new FileInfo(updateFilePath).Length;

                // 清理上次更新可能留下的中间文件
                if (File.Exists(backupPath))
                {
                    try { File.Delete(backupPath); } catch { }
                }
                if (File.Exists(stagedPath))
                {
                    try { File.Delete(stagedPath); } catch { }
                }

                // 先在目标目录生成完整的新文件，避免复制中断留下半成品 exe。
                File.Copy(updateFilePath, stagedPath, true);
                var stagedFileInfo = new FileInfo(stagedPath);
                if (!stagedFileInfo.Exists || stagedFileInfo.Length != updateFileSize)
                {
                    throw new IOException(
                        $"Staged update size mismatch. Expected: {updateFileSize}, Actual: {stagedFileInfo.Length}");
                }

                // 1. 重命名当前运行的exe为 .old（这是Windows允许的）
                File.Move(currentExePath, backupPath);

                // 2. 只有已完成校验的新文件才能变成正式文件名
                File.Move(stagedPath, currentExePath);
                var newFileInfo = new FileInfo(currentExePath);
                if (!newFileInfo.Exists || newFileInfo.Length != updateFileSize)
                {
                    throw new IOException("New file verification failed");
                }
                stagedPath = null;

                // 3. 清理标记文件和更新文件
                try
                {
                    File.Delete(flagFilePath);
                    File.Delete(updateFilePath);
                }
                catch { }

                // 4. 启动新版本
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = currentExePath,
                    UseShellExecute = true,
                    WorkingDirectory = currentExeDir
                });

                // 5. 延迟清理旧文件
                TryCleanupOldFile(backupPath);

                Environment.Exit(0);
            }
            catch (Exception ex)
            {
                // 更新失败，尝试回滚
                System.Diagnostics.Debug.WriteLine($"Update failed: {ex.Message}, attempting rollback");

                if (backupPath != null && File.Exists(backupPath) && !File.Exists(currentExePath))
                {
                    try
                    {
                        File.Move(backupPath, currentExePath);
                        System.Diagnostics.Debug.WriteLine("Rollback successful");
                    }
                    catch (Exception rollbackEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"Rollback failed: {rollbackEx.Message}");
                    }
                }

                // 继续正常启动（旧版本）
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to apply pending update at startup: {ex.Message}");
        }
    }

    /// <summary>
    /// 尝试在后台清理旧版本文件
    /// </summary>
    private static void TryCleanupOldFile(string oldFilePath)
    {
        try
        {
            // 使用 cmd 启动延迟删除（等待当前进程退出后再删除）
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/C timeout /t 3 /nobreak >nul && del \"{oldFilePath}\" /F /Q",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
            };
            System.Diagnostics.Process.Start(psi);
        }
        catch { }
    }

    /// <summary>
    /// 应用程序的主入口点
    /// </summary>
    [STAThread]
    static void Main()
    {
        // 首先检查是否有待安装的更新，尝试在启动前应用
        TryApplyPendingUpdateAtStartup();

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
