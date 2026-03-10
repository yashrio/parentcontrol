namespace ParentControl.Cloud.Server.Models;

/// <summary>
/// 版本信息模型
/// </summary>
public class VersionInfo
{
    /// <summary>
    /// 版本号，如 "1.2.3"
    /// </summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>
    /// 最低兼容版本
    /// </summary>
    public string MinimumVersion { get; set; } = string.Empty;

    /// <summary>
    /// 下载地址
    /// </summary>
    public string DownloadUrl { get; set; } = string.Empty;

    /// <summary>
    /// 更新日志
    /// </summary>
    public string Changelog { get; set; } = string.Empty;

    /// <summary>
    /// 文件大小（字节）
    /// </summary>
    public long FileSize { get; set; }

    /// <summary>
    /// 文件 SHA256 哈希
    /// </summary>
    public string FileHash { get; set; } = string.Empty;

    /// <summary>
    /// 发布日期
    /// </summary>
    public DateTime ReleaseDate { get; set; }

    /// <summary>
    /// 是否强制更新
    /// </summary>
    public bool IsMandatory { get; set; }
}
