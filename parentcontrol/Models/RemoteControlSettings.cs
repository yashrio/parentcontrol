namespace parentcontrol.Models;

/// <summary>
/// 远程控制设置
/// </summary>
public class RemoteControlSettings
{
    /// <summary>
    /// 服务器URL
    /// </summary>
    public string ServerUrl { get; set; } = "wss://parentctrol.zslcai.com";

    /// <summary>
    /// 设备ID
    /// </summary>
    public string DeviceId { get; set; } = "DESKTOP-HA84E22";

    /// <summary>
    /// 认证令牌
    /// </summary>
    public string Token { get; set; } = "DESKTOP-HA84E22:PmEgfqR7fT+HlD8UqnUF151Xkl/g8NX+mRGMIPTbYqE=";

    /// <summary>
    /// 是否自动连接
    /// </summary>
    public bool AutoConnect { get; set; } = true;
}
