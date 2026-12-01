using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace SysMonitorPct;

/// <summary>
/// Runs in Session 0 and keeps one agent alive in every active interactive session.
/// </summary>
public sealed class ServiceRuntime
{
    private readonly ILogger<ServiceRuntime> _logger;
    private readonly HashSet<int> _knownAgents = new();
    private string? _lastSessionSignature;

    public ServiceRuntime(ILogger<ServiceRuntime> logger)
    {
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ParentControl guard service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                EnsureSessionAgents();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to ensure session agents");
                RuntimeLog.Write("service", $"Ensure session agents failed: {ex}");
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

        _logger.LogInformation("ParentControl guard service stopped");
    }

    private void EnsureSessionAgents()
    {
        var sessionIds = SessionLauncher.GetActiveInteractiveSessionIds();
        var sessionSignature = string.Join(",", sessionIds);
        if (!string.Equals(sessionSignature, _lastSessionSignature, StringComparison.Ordinal))
        {
            RuntimeLog.Write("service", $"Active interactive sessions changed to: {sessionSignature}");
            _lastSessionSignature = sessionSignature;
        }

        _logger.LogInformation("Active interactive sessions: {SessionIds}",
            string.Join(",", sessionIds));

        foreach (var sessionId in sessionIds)
        {
            var agentExists = AgentProcessLocator.IsRunning(sessionId);
            if (agentExists)
            {
                if (_knownAgents.Add(sessionId))
                {
                    RuntimeLog.Write("service", $"Session {sessionId} agent is online");
                }
                continue;
            }

            if (_knownAgents.Remove(sessionId))
            {
                RuntimeLog.Write("service", $"Session {sessionId} agent is missing; restarting");
            }

            RuntimeLog.Write("service", $"Attempting to start session agent in session {sessionId}");
            _logger.LogInformation("Starting session agent in session {SessionId}", sessionId);
            var result = SessionLauncher.StartAgent(sessionId, out var errorCode);
            RuntimeLog.Write("service", $"Start agent in session {sessionId}: {result}, error={errorCode}");
            if (!result)
            {
                _logger.LogWarning(
                    "Failed to start session agent in session {SessionId}, Win32 error {ErrorCode}",
                    sessionId, errorCode);
            }
        }
    }

}
