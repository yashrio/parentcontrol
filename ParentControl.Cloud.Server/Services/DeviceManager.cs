using System.Collections.Concurrent;
using ParentControl.Shared.Protocol;

namespace ParentControl.Cloud.Server.Services;

/// <summary>
/// 设备管理器 - 管理设备注册、状态和查询
/// </summary>
public class DeviceManager
{
    private readonly ConcurrentDictionary<string, DeviceStatus> _devices = new();
    private readonly ILogger<DeviceManager> _logger;

    public DeviceManager(ILogger<DeviceManager> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 注册或更新设备
    /// </summary>
    public void RegisterDevice(DeviceStatus status)
    {
        // Each status message is a complete deserialized snapshot. Replacing the
        // stored object avoids newly added protocol fields being dropped here.
        _devices[status.DeviceId] = status;

        _logger.LogInformation($"Device registered/updated: {status.DeviceId}, Online: {status.IsOnline}, Locked: {status.IsLocked}");
    }

    /// <summary>
    /// 获取设备信息
    /// </summary>
    public DeviceStatus? GetDevice(string deviceId)
    {
        if (_devices.TryGetValue(deviceId, out var device))
        {
            return device;
        }
        return null;
    }

    /// <summary>
    /// 更新设备状态
    /// </summary>
    public void UpdateDeviceStatus(string deviceId, DeviceStatus status)
    {
        if (_devices.TryGetValue(deviceId, out var existing))
        {
            existing.IsOnline = status.IsOnline;
            existing.LastSeen = status.LastSeen;
            existing.IsLocked = status.IsLocked;
            existing.UsageSeconds = status.UsageSeconds;
            existing.RemainingSeconds = status.RemainingSeconds;
            existing.SessionStartTime = status.SessionStartTime;
            existing.BlockCount = status.BlockCount;

            _logger.LogDebug($"Device status updated: {deviceId}");
        }
        else
        {
            _logger.LogWarning($"Device not found: {deviceId}");
        }
    }

    /// <summary>
    /// 获取所有设备
    /// </summary>
    public IEnumerable<DeviceStatus> GetAllDevices()
    {
        return _devices.Values;
    }

    /// <summary>
    /// 获取在线设备
    /// </summary>
    public IEnumerable<DeviceStatus> GetOnlineDevices()
    {
        return _devices.Values.Where(d => d.IsOnline);
    }

    /// <summary>
    /// 标记设备离线
    /// </summary>
    public void MarkDeviceOffline(string deviceId)
    {
        if (_devices.TryGetValue(deviceId, out var device))
        {
            device.IsOnline = false;
            device.LastSeen = DateTime.UtcNow;
            _logger.LogInformation($"Device marked offline: {deviceId}");
        }
    }

    /// <summary>
    /// 获取设备数量
    /// </summary>
    public int GetDeviceCount()
    {
        return _devices.Count;
    }

    /// <summary>
    /// 获取在线设备数量
    /// </summary>
    public int GetOnlineDeviceCount()
    {
        return _devices.Values.Count(d => d.IsOnline);
    }
}
