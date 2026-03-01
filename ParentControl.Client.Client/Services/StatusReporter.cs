using Microsoft.Extensions.Logging;
using ParentControl.Shared.Protocol;

namespace ParentControl.Client.Client.Services;

/// <summary>
/// 状态报告器 - 定期上报设备状态到服务器
/// </summary>
public class StatusReporter : IDisposable
{
    private readonly RemoteControlClient _client;
    private readonly ILogger<StatusReporter> _logger;
    private readonly Timer _reportTimer;
    private readonly string _deviceId;
    private readonly Func<DeviceStatus> _createStatusFunc;
    private bool _disposed;

    public StatusReporter(
        RemoteControlClient client,
        string deviceId,
        Func<DeviceStatus> createStatusFunc,
        ILogger<StatusReporter> logger)
    {
        _client = client;
        _deviceId = deviceId;
        _createStatusFunc = createStatusFunc;
        _logger = logger;
        // 每10秒上报一次状态
        _reportTimer = new Timer(
            ReportStatusCallback,
            null,
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(10));
        _logger.LogInformation("StatusReporter initialized");
    }

    /// <summary>
    /// 定时回调
    /// </summary>
    private void ReportStatusCallback(object? state)
    {
        ReportStatus();
    }

    /// <summary>
    /// 上报状态
    /// </summary>
    public void ReportStatus()
    {
        try
        {
            if (!_client.IsConnected)
            {
                _logger.LogWarning("Not connected, skipping status report");
                return;
            }

            var status = _createStatusFunc();
            status.DeviceId = _deviceId;
            status.IsOnline = true;
            status.LastSeen = DateTime.UtcNow;
            
            _logger.LogInformation($"Creating status: MaxDailyMinutes={status.MaxDailyMinutes}, EnableDailyLimit={status.EnableDailyLimit}");

            var statusMessage = new StatusMessage
            {
                Type = MessageType.Status,
                DeviceId = _deviceId,
                Status = status
            };

            // 异步发送
            _ = Task.Run(async () =>
            {
                try
                {
                    await _client.SendMessageAsync(statusMessage);
                    _logger.LogDebug("Status reported successfully");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to report status");
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating status message");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _reportTimer.Dispose();
        _logger.LogInformation("StatusReporter disposed");
    }
}
