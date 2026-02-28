using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SysMonitorPct;

internal static class Program
{
    public static void Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        
        builder.Services.AddSingleton<MonitorService>();
        builder.Services.AddHostedService<MonitorWorker>();
        
        var host = builder.Build();
        
        // Run as background process (no console window since OutputType is WinExe)
        host.Run();
    }
}
