using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SysMonitorPct;

internal static class Program
{
    public static void Main(string[] args)
    {
        if (ContainsArgument(args, "--session-agent"))
        {
            RunSessionAgent(args);
            return;
        }

        var builder = Host.CreateApplicationBuilder(args);

        // Windows Service mode. The service never starts the UI directly because
        // services run in Session 0; it starts a session agent in the user desktop.
        builder.Services.AddWindowsService(options => options.ServiceName = "SysMonitorPct");

        builder.Services.AddSingleton<ServiceRuntime>();
        builder.Services.AddHostedService<ServiceWorker>();
        
        var host = builder.Build();

        host.Run();
    }

    private static void RunSessionAgent(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddSingleton<MonitorService>();
        builder.Services.AddHostedService<SessionAgentWorker>();

        var host = builder.Build();
        host.Run();
    }

    private static bool ContainsArgument(string[] args, string name) =>
        args.Any(arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));
}
