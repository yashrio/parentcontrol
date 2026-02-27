using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SysMonitorPct;

/// <summary>
/// 后台监控工作者
/// </summary>
public class MonitorWorker : BackgroundService
{
    private readonly MonitorService _monitorService;
    private readonly ILogger<MonitorWorker> _logger;

    public MonitorWorker(MonitorService monitorService, ILogger<MonitorWorker> logger)
    {
        _monitorService = monitorService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ParentControl 监控服务已启动");
        _logger.LogInformation("监控目标: parentcontrol.exe");
        
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _monitorService.PerformCheck();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "执行监控检查时出错");
            }
            
            await Task.Delay(_monitorService.MonitorIntervalSeconds * 1000, stoppingToken);
        }
        
        _logger.LogInformation("ParentControl 监控服务已停止");
    }
}
