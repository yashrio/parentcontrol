using Microsoft.AspNetCore.Mvc;
using System.Linq;
using ParentControl.Cloud.Server.Services;

namespace ParentControl.Cloud.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DevicesController : ControllerBase
{
    private readonly Services.DeviceManager _deviceManager;
    private readonly Services.ConnectionManager _connectionManager;

    public DevicesController(
        Services.DeviceManager deviceManager,
        Services.ConnectionManager connectionManager)
    {
        _deviceManager = deviceManager;
        _connectionManager = connectionManager;
    }

    /// <summary>
    /// 获取所有设备
    /// </summary>
    [HttpGet]
    public IActionResult GetAllDevices()
    {
        var devices = _deviceManager.GetAllDevices();
        return Ok(devices);
    }

    /// <summary>
    /// 获取指定设备
    /// </summary>
    [HttpGet("{deviceId}")]
    public IActionResult GetDevice(string deviceId)
    {
        var device = _deviceManager.GetDevice(deviceId);
        if (device == null)
        {
            return NotFound(new { success = false, message = $"Device {deviceId} not found" });
        }
        return Ok(device);
    }

    /// <summary>
    /// 获取在线设备（包含完整状态）
    /// </summary>
    [HttpGet("online-details")]
    public IActionResult GetOnlineDevicesWithStatus()
    {
        var devices = _deviceManager.GetOnlineDevices();
        return Ok(devices.Select(d => new
        {
            deviceId = d.DeviceId,
            isOnline = d.IsOnline,
            isLocked = d.IsLocked,
            lastSeen = d.LastSeen.ToString("o"),
            usageSeconds = d.UsageSeconds,
            remainingSeconds = d.RemainingSeconds,
            maxDailyMinutes = d.MaxDailyMinutes,
            enableDailyLimit = d.EnableDailyLimit,
            enableTimeSlotLimit = d.EnableTimeSlotLimit,
            enableAppBlocking = d.EnableAppBlocking,
            monitorIntervalSeconds = d.MonitorIntervalSeconds,
            actionOnTimeLimit = d.ActionOnTimeLimit,
            timeLimitWarningSeconds = d.TimeLimitWarningSeconds,
            timeLimitActionDelaySeconds = d.TimeLimitActionDelaySeconds,
            timeSlotsCount = d.TimeSlotsCount,
            blockedAppsCount = d.BlockedAppsCount,
            sessionStartTime = d.SessionStartTime?.ToString("o"),
            blockCount = d.BlockCount,
            appUsages = d.AppUsages,
            version = d.Version,
            scenarioTemplates = d.ScenarioTemplates,
            activeScenarioId = d.ActiveScenarioId
        }));
    }
    /// <summary>
    /// 获取在线设备
    /// </summary>
    [HttpGet("online")]
    public IActionResult GetOnlineDevices()
    {
        var devices = _deviceManager.GetOnlineDevices();
        return Ok(devices);
    }

    /// <summary>
    /// 获取设备统计
    /// </summary>
    [HttpGet("stats")]
    public IActionResult GetStats()
    {
        var stats = new
        {
            totalDevices = _deviceManager.GetDeviceCount(),
            onlineDevices = _deviceManager.GetOnlineDeviceCount(),
            activeConnections = _connectionManager.GetConnectionCount()
        };
        return Ok(stats);
    }
}
