using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using parentcontrol.Models;
using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

/// <summary>
/// 用本机临时的 HTTP 服务模拟更新服务器，验证“检查 → 下载 → 校验 → 写标记”的完整流程。
/// 更新文件写在临时目录里，不会碰这台电脑真实的更新目录。
/// </summary>
public class UpdateServiceTests : IDisposable
{
    private readonly string _updatesDirectory;
    private readonly HttpListener _listener;
    private readonly string _baseUrl;
    private readonly byte[] _payload;
    private readonly string _publishedHash;
    private volatile string _publishedVersion = "9.9.9";
    private volatile int _versionStatus = 200;
    private volatile int _downloadStatus = 200;
    private int _downloadCount;

    public UpdateServiceTests()
    {
        _updatesDirectory = Path.Combine(Path.GetTempPath(), $"parentcontrol-update-{Guid.NewGuid():N}");
        _payload = new byte[300_000];
        new Random(12345).NextBytes(_payload);
        using (var sha = SHA256.Create())
        {
            _publishedHash = Convert.ToHexString(sha.ComputeHash(_payload)).ToLowerInvariant();
        }

        var port = FindFreePort();
        _baseUrl = $"http://127.0.0.1:{port}";
        _listener = new HttpListener();
        _listener.Prefixes.Add($"{_baseUrl}/");
        _listener.Start();
        _ = Task.Run(ServeAsync);
    }

    [Fact]
    public async Task Checks_And_Silently_Downloads_A_Newer_Version()
    {
        var service = CreateService();

        var versionInfo = await service.CheckForUpdateAsync();

        Assert.NotNull(versionInfo);
        Assert.Equal("9.9.9", versionInfo!.Version);
        Assert.Equal(_payload.Length, versionInfo.FileSize);
        Assert.Null(service.LastCheckError);

        var downloadedPath = await service.DownloadUpdateSilentAsync(versionInfo);

        Assert.NotNull(downloadedPath);
        Assert.Equal(Path.Combine(_updatesDirectory, "ParentControl-9.9.9.exe"), downloadedPath);
        Assert.Equal(_payload, await File.ReadAllBytesAsync(downloadedPath!));
        Assert.Null(service.LastDownloadError);

        // 标记文件记录了版本、路径、哈希和大小，供启动时校验和安装
        var pending = service.GetPendingUpdate();
        Assert.NotNull(pending);
        Assert.Equal("9.9.9", pending!.Version);
        Assert.Equal(downloadedPath, pending.FilePath);
        Assert.Equal(_publishedHash, pending.FileHash);
        Assert.Equal(_payload.Length, pending.FileSize);

        // 没有留下临时文件
        Assert.Empty(Directory.GetFiles(_updatesDirectory, "*.part"));
        Assert.Equal(1, _downloadCount);
    }

    [Fact]
    public async Task The_Same_Version_Is_Not_Downloaded_Twice()
    {
        var service = CreateService();
        var versionInfo = await service.CheckForUpdateAsync();
        var first = await service.DownloadUpdateSilentAsync(versionInfo!);

        var second = await service.DownloadUpdateSilentAsync(versionInfo!);
        var third = await service.DownloadUpdateSilentAsync(versionInfo!);

        Assert.Equal(first, second);
        Assert.Equal(first, third);
        Assert.Equal(1, _downloadCount);
        Assert.Equal(_payload, await File.ReadAllBytesAsync(first!));
    }

    [Fact]
    public async Task A_Download_That_Does_Not_Match_The_Published_Hash_Is_Rejected()
    {
        var service = CreateService();
        var versionInfo = await service.CheckForUpdateAsync();
        // 版本信息里写的是另一个文件的哈希
        var wrongInfo = new VersionInfo
        {
            Version = versionInfo!.Version,
            FileSize = _payload.Length,
            FileHash = new string('0', 64)
        };

        var downloadedPath = await service.DownloadUpdateSilentAsync(wrongInfo);

        Assert.Null(downloadedPath);
        Assert.Contains("校验值", service.LastDownloadError);
        Assert.Null(service.GetPendingUpdate());
        Assert.Empty(Directory.GetFiles(_updatesDirectory, "*.exe"));
        Assert.Empty(Directory.GetFiles(_updatesDirectory, "*.part"));
    }

    [Fact]
    public async Task A_Download_With_The_Wrong_Size_Is_Rejected()
    {
        var service = CreateService();
        var versionInfo = await service.CheckForUpdateAsync();
        versionInfo!.FileSize += 1;

        var downloadedPath = await service.DownloadUpdateSilentAsync(versionInfo);

        Assert.Null(downloadedPath);
        Assert.Contains("大小", service.LastDownloadError);
        Assert.Null(service.GetPendingUpdate());
    }

    [Fact]
    public async Task When_No_Newer_Version_Is_Published_The_Check_Returns_Null_Without_Error()
    {
        var service = CreateService(publishedVersion: "1.0.0");

        var versionInfo = await service.CheckForUpdateAsync();

        Assert.Null(versionInfo);
        Assert.Null(service.LastCheckError);
        Assert.Equal(0, _downloadCount);
    }

    [Fact]
    public async Task A_Failing_Update_Server_Is_Reported_As_An_Error_Not_As_Up_To_Date()
    {
        var service = CreateService();
        _versionStatus = 500;

        var versionInfo = await service.CheckForUpdateAsync();

        Assert.Null(versionInfo);
        Assert.Contains("500", service.LastCheckError);
        Assert.Equal(0, _downloadCount);
    }

    [Fact]
    public async Task A_Failing_Download_Is_Reported_And_Leaves_No_Flag()
    {
        var service = CreateService();
        var versionInfo = await service.CheckForUpdateAsync();
        _downloadStatus = 404;

        var downloadedPath = await service.DownloadUpdateSilentAsync(versionInfo!);

        Assert.Null(downloadedPath);
        Assert.Contains("404", service.LastDownloadError);
        Assert.Null(service.GetPendingUpdate());
    }

    private UpdateService CreateService(string publishedVersion = "9.9.9")
    {
        _publishedVersion = publishedVersion;
        var service = new UpdateService(null, _updatesDirectory);
        service.SetServerUrl(_baseUrl);
        return service;
    }

    private async Task ServeAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception)
            {
                return;
            }

            try
            {
                await RespondAsync(context);
            }
            catch (Exception)
            {
                // 客户端提前断开时忽略
            }
        }
    }

    private async Task RespondAsync(HttpListenerContext context)
    {
        var response = context.Response;
        var path = context.Request.Url?.AbsolutePath ?? string.Empty;

        // 与真实服务端一致：不缓存
        response.Headers.Add("Cache-Control", "no-cache, no-store, must-revalidate");

        if (path == "/api/update/version")
        {
            if (_versionStatus != 200)
            {
                response.StatusCode = _versionStatus;
                response.Close();
                return;
            }

            // 字段和格式与服务端接口一致
            var json = JsonSerializer.Serialize(new
            {
                success = true,
                data = new
                {
                    version = _publishedVersion,
                    minimumVersion = "1.0.0",
                    downloadUrl = "/updates/parentcontrol.exe",
                    changelog = string.Empty,
                    fileSize = _payload.Length,
                    fileHash = _publishedHash,
                    releaseDate = DateTime.UtcNow,
                    isMandatory = false
                }
            });
            var buffer = Encoding.UTF8.GetBytes(json);
            response.ContentType = "application/json";
            response.ContentLength64 = buffer.Length;
            await response.OutputStream.WriteAsync(buffer);
            response.Close();
            return;
        }

        if (path == "/api/update/download")
        {
            Interlocked.Increment(ref _downloadCount);
            if (_downloadStatus != 200)
            {
                response.StatusCode = _downloadStatus;
                response.Close();
                return;
            }

            response.ContentType = "application/octet-stream";
            response.Headers.Add("Content-Disposition", "attachment; filename=parentcontrol.exe");
            response.ContentLength64 = _payload.Length;
            await response.OutputStream.WriteAsync(_payload);
            response.Close();
            return;
        }

        response.StatusCode = 404;
        response.Close();
    }

    private static int FindFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public void Dispose()
    {
        try
        {
            if (_listener.IsListening)
            {
                _listener.Stop();
            }
            _listener.Close();
        }
        catch
        {
        }

        try
        {
            if (Directory.Exists(_updatesDirectory))
            {
                Directory.Delete(_updatesDirectory, true);
            }
        }
        catch (IOException)
        {
            // 临时目录被占用时留给系统清理
        }
    }
}
