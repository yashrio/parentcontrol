using System.Net.WebSockets;
using System.Collections.Concurrent;

namespace ParentControl.Cloud.Server.Services;

/// <summary>
/// WebSocket 连接管理器
/// </summary>
public class ConnectionManager
{
    private readonly ConcurrentDictionary<string, WebSocket> _connections = new();
    private readonly ConcurrentDictionary<string, string> _deviceToConnectionId = new();

    /// <summary>
    /// 添加连接
    /// </summary>
    public void AddConnection(string connectionId, WebSocket socket)
    {
        _connections.TryAdd(connectionId, socket);
    }

    /// <summary>
    /// 关联设备 ID 和连接 ID
    /// </summary>
    public void AssociateDevice(string deviceId, string connectionId)
    {
        _deviceToConnectionId.TryAdd(deviceId, connectionId);
    }

    /// <summary>
    /// 获取设备的 WebSocket 连接
    /// </summary>
    public WebSocket? GetDeviceConnection(string deviceId)
    {
        if (_deviceToConnectionId.TryGetValue(deviceId, out var connectionId))
        {
            _connections.TryGetValue(connectionId, out var socket);
            return socket;
        }
        return null;
    }

    /// <summary>
    /// 移除连接
    /// </summary>
    public void RemoveConnection(string connectionId)
    {
        // 查找关联的设备 ID
        var deviceId = _deviceToConnectionId.FirstOrDefault(x => x.Value == connectionId).Key;
        if (!string.IsNullOrEmpty(deviceId))
        {
            _deviceToConnectionId.TryRemove(deviceId, out _);
        }
        _connections.TryRemove(connectionId, out _);
    }

    /// <summary>
    /// 获取所有在线设备 ID
    /// </summary>
    public IEnumerable<string> GetOnlineDevices()
    {
        return _deviceToConnectionId.Keys;
    }

    /// <summary>
    /// 获取连接数
    /// </summary>
    public int GetConnectionCount()
    {
        return _connections.Count;
    }
}
