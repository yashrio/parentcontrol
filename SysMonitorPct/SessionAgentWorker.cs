using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SysMonitorPct;

/// <summary>
/// Interactive-session watchdog for parentcontrol.exe.
/// </summary>
public sealed class SessionAgentWorker : BackgroundService
{
    private readonly MonitorService _monitorService;
    private readonly ILogger<SessionAgentWorker> _logger;
    private readonly IHostApplicationLifetime _applicationLifetime;
    private ShutdownGuardWindow? _guardWindow;
    private Task? _messageLoop;
    private Mutex? _sessionMutex;

    public SessionAgentWorker(
        MonitorService monitorService,
        ILogger<SessionAgentWorker> logger,
        IHostApplicationLifetime applicationLifetime)
    {
        _monitorService = monitorService;
        _logger = logger;
        _applicationLifetime = applicationLifetime;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var sessionId = System.Diagnostics.Process.GetCurrentProcess().SessionId;
        _sessionMutex = new Mutex(
            true,
            SessionAgentMutex.GetName(sessionId),
            out var createdNew);

        if (!createdNew)
        {
            RuntimeLog.Write("session-agent", $"Duplicate agent detected in session {sessionId}; exiting");
            _applicationLifetime.StopApplication();
            return;
        }

        _monitorService.MonitorIntervalSeconds = 3;
        _monitorService.ProcessCheckIntervalSeconds = 3;
        _guardWindow = new ShutdownGuardWindow();

        _messageLoop = Task.Factory.StartNew(
            _guardWindow.Run,
            stoppingToken,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        _logger.LogInformation("ParentControl session agent started in session {SessionId}",
            System.Diagnostics.Process.GetCurrentProcess().SessionId);
        RuntimeLog.Write(
            "session-agent",
            $"Started in session {System.Diagnostics.Process.GetCurrentProcess().SessionId}");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    _monitorService.PerformCheck();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "ParentControl session agent check failed");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
        finally
        {
            try
            {
                _sessionMutex.ReleaseMutex();
            }
            catch
            {
                // The process may be terminating after losing mutex ownership.
            }
            _sessionMutex.Dispose();
            _guardWindow.Stop();
            if (_messageLoop.IsCompleted)
            {
                await _messageLoop;
            }
            _logger.LogInformation("ParentControl session agent stopped");
        }
    }
}
