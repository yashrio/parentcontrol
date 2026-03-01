using parentcontrol.Services;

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

            // 初始化服务
            var settingsService = new SettingsService();
            var monitorService = new MonitorService(settingsService);

            // 运行主窗体
            Application.Run(new MainForm(settingsService, monitorService));
        }
        finally
        {
            // 释放 Mutex
            _mutex?.ReleaseMutex();
            _mutex?.Dispose();
        }
    }

}
