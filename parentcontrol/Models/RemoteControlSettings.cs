namespace parentcontrol.Models;

/// <summary>
/// 远程控制设置
/// </summary>
public class RemoteControlSettings
{
    /// <summary>
    /// 服务器URL - 默认从环境变量 PARENTCONTROL_SERVER_URL 获取
    /// </summary>
    public string ServerUrl { get; set; } = Environment.GetEnvironmentVariable("PARENTCONTROL_SERVER_URL") ?? "wss://parentctrol.zslcai.com";

    /// <summary>
    /// 设备ID - 默认从环境变量 PARENTCONTROL_DEVICE_ID 获取
    /// </summary>
    public string DeviceId { get; set; } = Environment.GetEnvironmentVariable("PARENTCONTROL_DEVICE_ID") ?? "";

    /// <summary>
    /// 认证令牌 - 默认从环境变量 PARENTCONTROL_TOKEN 获取
    /// </summary>
    public string Token { get; set; } = Environment.GetEnvironmentVariable("PARENTCONTROL_TOKEN") ?? "";

    /// <summary>
    /// 是否自动连接 - 默认从环境变量 PARENTCONTROL_AUTO_CONNECT 获取，默认为 true
    /// </summary>
    public bool AutoConnect
    {
        get
        {
            var envValue = Environment.GetEnvironmentVariable("PARENTCONTROL_AUTO_CONNECT");
            if (bool.TryParse(envValue, out var result))
            {
                return result;
            }
            return _autoConnect;
        }
        set => _autoConnect = value;
    }
    private bool _autoConnect = true;
}
