namespace parentcontrol.Models;

/// <summary>
/// 远程控制设置
/// </summary>
public class RemoteControlSettings
{
    /// <summary>
    /// 服务器URL
    /// </summary>
    public string ServerUrl { get; set; } = "ws://localhost:5505";

    /// <summary>
    /// 设备ID
    /// </summary>
    public string DeviceId { get; set; } = Environment.MachineName;

    /// <summary>
    /// 认证令牌
    /// </summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>
    /// 是否自动连接
    /// </summary>
    public bool AutoConnect { get; set; } = true;
}
