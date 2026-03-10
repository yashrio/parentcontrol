using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using ParentControl.Cloud.Server.Models;

namespace ParentControl.Cloud.Server.Controllers;

/// <summary>
/// 更新服务控制器
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class UpdateController : ControllerBase
{
    private readonly ILogger<UpdateController> _logger;
    private readonly IWebHostEnvironment _environment;

    public UpdateController(ILogger<UpdateController> logger, IWebHostEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    /// <summary>
    /// 获取最新版本信息
    /// </summary>
    [HttpGet("version")]
    public IActionResult GetVersion()
    {
        try
        {
            var versionFilePath = Path.Combine(_environment.WebRootPath, "updates", "version.json");

            if (!System.IO.File.Exists(versionFilePath))
            {
                _logger.LogWarning("Version file not found at {Path}", versionFilePath);
                return NotFound(new { success = false, message = "Version information not available" });
            }

            var json = System.IO.File.ReadAllText(versionFilePath);
            var versionInfo = JsonSerializer.Deserialize<VersionInfo>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (versionInfo == null)
            {
                return StatusCode(500, new { success = false, message = "Failed to parse version information" });
            }

            return Ok(new { success = true, data = versionInfo });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving version information");
            return StatusCode(500, new { success = false, message = "Internal server error" });
        }
    }

    /// <summary>
    /// 下载更新文件
    /// </summary>
    [HttpGet("download")]
    public IActionResult DownloadUpdate()
    {
        try
        {
            var versionFilePath = Path.Combine(_environment.WebRootPath, "updates", "version.json");

            if (!System.IO.File.Exists(versionFilePath))
            {
                return NotFound(new { success = false, message = "Version information not available" });
            }

            var json = System.IO.File.ReadAllText(versionFilePath);
            var versionInfo = JsonSerializer.Deserialize<VersionInfo>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (versionInfo == null)
            {
                return StatusCode(500, new { success = false, message = "Failed to parse version information" });
            }

            // 从下载 URL 中提取文件名，或使用默认文件名
            var fileName = Path.GetFileName(versionInfo.DownloadUrl);
            if (string.IsNullOrEmpty(fileName))
            {
                fileName = $"ParentControl-{versionInfo.Version}.exe";
            }

            var updateFilePath = Path.Combine(_environment.WebRootPath, "updates", fileName);

            if (!System.IO.File.Exists(updateFilePath))
            {
                _logger.LogWarning("Update file not found at {Path}", updateFilePath);
                return NotFound(new { success = false, message = "Update file not found" });
            }

            var fileInfo = new FileInfo(updateFilePath);
            _logger.LogInformation("Serving update file: {FileName}, Size: {FileSize} bytes", fileName, fileInfo.Length);

            // 设置响应头，确保不缓存且支持断点续传
            Response.Headers.Append("Accept-Ranges", "bytes");
            Response.Headers.Append("Cache-Control", "no-cache, no-store, must-revalidate");
            Response.Headers.Append("Pragma", "no-cache");
            Response.Headers.Append("Expires", "0");

            // 使用 FileStreamResult 并设置正确的 Content-Length
            var fileStream = System.IO.File.OpenRead(updateFilePath);
            return new FileStreamResult(fileStream, "application/octet-stream")
            {
                FileDownloadName = fileName,
                EnableRangeProcessing = true
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading update file");
            return StatusCode(500, new { success = false, message = "Internal server error" });
        }
    }
}
