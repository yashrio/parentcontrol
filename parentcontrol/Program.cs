using parentcontrol.Services;

namespace parentcontrol;

internal static class Program
{
    /// <summary>
    /// 应用程序的主入口点
    /// </summary>
    [STAThread]
    static void Main()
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
}
