using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.WindowsServices;

namespace SysMonitorPct;

internal static class Program
{
    public static void Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        
        builder.Services.AddWindowsService(options =>
        {
            options.ServiceName = "SysMonitorPct";
        });
        
        builder.Services.AddSingleton<MonitorService>();
        builder.Services.AddHostedService<MonitorWorker>();
        
        var host = builder.Build();
        host.Run();
    }
}
