using System.ComponentModel;
using System.Diagnostics;
using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

/// <summary>
/// 这些测试只使用假的启动函数和临时的“开始菜单”目录，不会真的打开任何程序。
/// </summary>
public class RemoteLaunchServiceTests : IDisposable
{
    private readonly string _root;
    private readonly string _programs;
    private readonly List<ProcessStartInfo> _started = new();

    public RemoteLaunchServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"parentcontrol-remote-launch-{Guid.NewGuid():N}");
        _programs = Path.Combine(_root, "Programs");
        Directory.CreateDirectory(_programs);
    }

    [Fact]
    public void Unknown_App_Id_Fails_Without_Starting_Anything()
    {
        var service = CreateService();

        var result = service.Launch("no-such-app");

        Assert.False(result.Success);
        Assert.Empty(_started);
    }

    [Fact]
    public void Missing_App_Id_Fails_Without_Starting_Anything()
    {
        var service = CreateService();

        Assert.All(new string?[] { null, string.Empty, "   " }, appId =>
            Assert.False(service.Launch(appId).Success));

        Assert.Empty(_started);
    }

    [Fact]
    public void Shortcut_Removed_After_Scan_Fails_Without_Starting_Anything()
    {
        var shortcut = CreateShortcut("被删除的应用.lnk");
        var catalog = CreateCatalog();
        var id = Assert.Single(catalog.GetEntries()).Id;
        File.Delete(shortcut);
        var service = CreateService(catalog);

        var result = service.Launch(id);

        Assert.False(result.Success);
        Assert.Contains("已经不存在", result.Message);
        Assert.Empty(_started);
    }

    [Fact]
    public void Launch_Opens_The_Start_Menu_Shortcut_Through_The_Shell()
    {
        var shortcut = CreateShortcut(Path.Combine("工具", "记事本.lnk"));
        var catalog = CreateCatalog();
        var service = CreateService(catalog);

        var result = service.Launch(catalog.Find(InstalledAppCatalog.GetId(shortcut))!.Id);

        Assert.True(result.Success);
        Assert.Equal("已启动“记事本”", result.Message);
        var startInfo = Assert.Single(_started);
        Assert.Equal(shortcut, startInfo.FileName);
        Assert.True(startInfo.UseShellExecute);
        Assert.Equal(Path.GetDirectoryName(shortcut), startInfo.WorkingDirectory);
    }

    [Fact]
    public void Locked_Session_Is_Pointed_Out_In_The_Result()
    {
        var id = CreateShortcut("记事本.lnk");
        var catalog = CreateCatalog();
        catalog.GetEntries();
        var service = CreateService(catalog, isSessionLocked: true);

        var result = service.Launch(catalog.Find(InstalledAppCatalog.GetId(id))!.Id);

        Assert.True(result.Success);
        Assert.Equal("已启动“记事本”。电脑当前处于锁屏状态，解锁后可见", result.Message);
    }

    [Fact]
    public void Start_Failure_Is_Reported_With_Its_Error_Code()
    {
        CreateShortcut("需要权限的应用.lnk");
        var catalog = CreateCatalog();
        var service = new RemoteLaunchService(
            catalog,
            _ => throw new Win32Exception(5, "拒绝访问"),
            startTimeout: TimeSpan.FromSeconds(5));

        var result = service.Launch(Assert.Single(catalog.GetEntries()).Id);

        Assert.False(result.Success);
        Assert.Contains("拒绝访问", result.Message);
        Assert.Contains("5", result.Message);
    }

    [Fact]
    public void Start_That_Too_Long_Is_Reported_As_Started()
    {
        // 需要管理员权限的程序会停在系统确认框上，这时不能把“还没返回”当成失败。
        CreateShortcut("需要确认的应用.lnk");
        var catalog = CreateCatalog();
        using var release = new ManualResetEventSlim();
        var service = new RemoteLaunchService(
            catalog,
            _ => release.Wait(),
            startTimeout: TimeSpan.FromMilliseconds(200));

        var result = service.Launch(Assert.Single(catalog.GetEntries()).Id);

        Assert.True(result.Success);
        Assert.Contains("可能需要在电脑上确认权限提示", result.Message);

        release.Set();
    }

    private InstalledAppCatalog CreateCatalog() =>
        new(new[] { _programs }, () => DateTime.Now);

    private RemoteLaunchService CreateService(
        InstalledAppCatalog? catalog = null,
        bool? isSessionLocked = null)
    {
        Func<bool>? sessionLocked = isSessionLocked is null ? null : () => isSessionLocked.Value;
        return new RemoteLaunchService(
            catalog ?? CreateCatalog(),
            startInfo => _started.Add(startInfo),
            sessionLocked,
            startTimeout: TimeSpan.FromSeconds(5));
    }

    private string CreateShortcut(string relativePath)
    {
        var path = Path.Combine(_programs, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // 只需要一个扩展名为 .lnk 的文件，扫描不读取快捷方式的内容。
        File.WriteAllBytes(path, Array.Empty<byte>());
        return path;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }
        catch (IOException)
        {
            // 临时目录被占用时留给系统清理。
        }
    }
}
