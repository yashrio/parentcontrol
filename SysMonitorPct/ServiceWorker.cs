using Microsoft.Extensions.Hosting;

namespace SysMonitorPct;

/// <summary>
/// Bridges the generic host lifetime to the Session 0 guard runtime.
/// </summary>
public sealed class ServiceWorker : BackgroundService
{
    private readonly ServiceRuntime _runtime;

    public ServiceWorker(ServiceRuntime runtime)
    {
        _runtime = runtime;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await _runtime.RunAsync(stoppingToken);
    }
}
