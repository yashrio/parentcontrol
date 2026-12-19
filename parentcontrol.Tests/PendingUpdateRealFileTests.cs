using System.Diagnostics;
using System.Reflection;
using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

/// <summary>
/// 真实文件的升级演练：用一个真的 Windows 可执行文件当作“正在运行的程序”，
/// 让它真的运行起来（于是它的 exe 被系统占用），再用真实的 PendingUpdateApplier 走一遍替换。
/// 之前那 13 项测试用的都是写着文字的假文件，没有进程占用它们，测不到“运行中的 exe 能不能被改名”。
/// 这里不会运行 parentcontrol.exe 本身（它有守护、关机等副作用），用的是系统自带的记事本。
/// </summary>
public class PendingUpdateRealFileTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"parentcontrol-realfix-{Guid.NewGuid():N}");
    private readonly string _updatesDirectory;
    private readonly string _flagFilePath;
    private readonly string _installedExePath;
    private readonly List<string> _log = new();
    private readonly List<ProcessStartInfo> _started = new();

    public PendingUpdateRealFileTests()
    {
        Directory.CreateDirectory(_root);
        _updatesDirectory = Path.Combine(_root, "updates");
        Directory.CreateDirectory(_updatesDirectory);
        _flagFilePath = Path.Combine(_updatesDirectory, "update.pending");
        _installedExePath = Path.Combine(_root, "parentcontrol.exe");

        // “已安装的程序”：系统自带的记事本（一个真的 exe，运行时会被系统占用）
        File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe"), _installedExePath);
    }

    [Fact]
    public void A_Running_Program_Can_Be_Replaced_And_The_New_One_Started()
    {
        // 新版本：另一个真的 exe（比记事本大），加上真实的哈希和大小
        var updatePath = Path.Combine(_updatesDirectory, "ParentControl-9.9.9.exe");
        File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "calc.exe"), updatePath);
        var hash = UpdateService.ComputeSha256(updatePath);
        var size = new FileInfo(updatePath).Length;
        File.WriteAllText(_flagFilePath, System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["version"] = "9.9.9",
            ["updateFilePath"] = updatePath,
            ["fileHash"] = hash,
            ["fileSize"] = size,
            ["targetExeName"] = "parentcontrol.exe",
            ["verified"] = true,
        }));

        // 让“已安装的程序”真的运行起来，于是它的文件被系统占用
        using var running = Process.Start(new ProcessStartInfo
        {
            FileName = _installedExePath,
            UseShellExecute = false,
            CreateNoWindow = true,
        })!;
        try
        {
            WaitFor(running, p => !p.HasExited, "the installed program to start");

            var applier = new PendingUpdateApplier(
                _flagFilePath,
                () => _installedExePath,
                startInfo => _started.Add(startInfo),
                path => PendingUpdateApplier.DeleteFileLater(path, 1),
                message => _log.Add(message));

            var result = applier.TryApply(out var detail);

            Assert.True(result == PendingUpdateApplyResult.Applied, $"result was {result}: {detail}; log: {string.Join(" | ", _log)}");
            // 正式文件名下面现在是新版本
            Assert.Equal(size, new FileInfo(_installedExePath).Length);
            // 更新标记这时还在：要留给新版本在它自己启动时清掉。
            // 更新器在这里就删掉的话，守护服务的文件监控器处理改名事件时标记已经不在，
            // 会把刚装好的新版本当成“被破坏”、用它备份的旧版本盖回去（见 GuardUpdateTests）。
            Assert.True(File.Exists(_flagFilePath), "the flag must stay until the new version confirms");
            Assert.True(File.Exists(updatePath), "the update package must stay until the new version confirms");
            // 新版本被启动了，路径是正式文件名
            Assert.Single(_started);
            Assert.Equal(_installedExePath, _started[0].FileName);
        }
        finally
        {
            TryKill(running);
        }
    }

    private static void WaitFor(Process process, Func<Process, bool> condition, string what)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!condition(process) && DateTime.UtcNow < deadline)
        {
            process.Refresh();
            Thread.Sleep(100);
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // 已经退出
        }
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
            // 临时目录被占用时留给系统清理
        }
    }
}
