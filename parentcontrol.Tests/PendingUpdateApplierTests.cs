using System.Diagnostics;
using System.Text;
using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

/// <summary>
/// 这些测试全部使用临时目录，不会碰这台电脑真实的更新目录，也不会启动任何程序。
/// </summary>
public class PendingUpdateApplierTests : IDisposable
{
    private readonly string _root;
    private readonly string _installDirectory;
    private readonly string _updatesDirectory;
    private readonly string _currentExePath;
    private readonly string _flagFilePath;
    private readonly List<ProcessStartInfo> _started = new();
    private readonly List<string> _deletedLater = new();
    private readonly List<string> _log = new();

    public PendingUpdateApplierTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"parentcontrol-applier-{Guid.NewGuid():N}");
        _installDirectory = Path.Combine(_root, "install");
        _updatesDirectory = Path.Combine(_root, "updates");
        Directory.CreateDirectory(_installDirectory);
        Directory.CreateDirectory(_updatesDirectory);
        _currentExePath = Path.Combine(_installDirectory, "parentcontrol.exe");
        File.WriteAllText(_currentExePath, "old-version");
        _flagFilePath = Path.Combine(_updatesDirectory, "update.pending");
    }

    [Fact]
    public void Without_A_Flag_Nothing_Happens()
    {
        var result = CreateApplier().TryApply(out _);

        Assert.Equal(PendingUpdateApplyResult.NoPendingUpdate, result);
        Assert.Equal("old-version", ReadCurrentExe());
        Assert.Empty(_started);
    }

    [Fact]
    public void Applies_A_Verified_Update_And_Starts_The_New_Version()
    {
        var update = WriteUpdate("new-version");
        WriteFlag("9.9.9", update, hash: Sha256(update), size: new FileInfo(update).Length);

        var result = CreateApplier().TryApply(out var detail);

        Assert.Equal(PendingUpdateApplyResult.Applied, result);
        Assert.Contains("9.9.9", detail);
        // 正式文件已经是新版本
        Assert.Equal("new-version", ReadCurrentExe());
        // 旧版本被挪到 .old，等进程结束后再删
        Assert.True(File.Exists(OldExePath));
        var deletedLater = Assert.Single(_deletedLater);
        Assert.Equal(OldExePath, deletedLater);
        // 更新标记和更新包这时还留着，由新版本在它自己启动时清掉：
        // 标记在，守护服务才知道“这是在更新”，不会用备份把新版本盖回去
        Assert.True(File.Exists(_flagFilePath));
        Assert.True(File.Exists(update));
        // 新版本被启动
        var started = Assert.Single(_started);
        Assert.Equal(_currentExePath, started.FileName);
        // 没有留下半成品
        Assert.False(File.Exists(NewExePath));
    }

    [Fact]
    public void The_New_Version_Confirms_The_Update_At_Its_Own_First_Start()
    {
        var update = WriteUpdate("new-version");
        WriteFlag("9.9.9", update, hash: Sha256(update), size: new FileInfo(update).Length);
        Assert.Equal(PendingUpdateApplyResult.Applied, CreateApplier().TryApply(out _));

        // 新版本第一次启动：它运行的就是刚装好的文件，所以版本是 9.9.9
        var startup = CreateApplier(runningVersion: new Version(9, 9, 9));
        var result = startup.TryApply(out var detail);

        Assert.Equal(PendingUpdateApplyResult.AlreadyApplied, result);
        Assert.False(File.Exists(_flagFilePath));
        Assert.False(File.Exists(update));
        // 装好的文件原封不动，也没有再启动一次
        Assert.Equal("new-version", ReadCurrentExe());
        Assert.Single(_started);
    }

    [Fact]
    public void A_Flag_Whose_Target_Is_Not_Newer_Is_Discarded_Instead_Of_Downgrading()
    {
        var update = WriteUpdate("older-build");
        var current = UpdateService.CurrentVersionString;
        WriteFlag(current, update);

        var result = CreateApplier().TryApply(out var detail);

        Assert.Equal(PendingUpdateApplyResult.AlreadyApplied, result);
        Assert.Equal("old-version", ReadCurrentExe());
        Assert.False(File.Exists(_flagFilePath));
        Assert.False(File.Exists(update));
        Assert.Empty(_started);
    }

    [Fact]
    public void A_Flag_With_A_Lower_Version_Is_Never_Downgraded_To()
    {
        var update = WriteUpdate("older-build");
        WriteFlag("0.0.1", update);

        var result = CreateApplier().TryApply(out _);

        Assert.Equal(PendingUpdateApplyResult.AlreadyApplied, result);
        Assert.Equal("old-version", ReadCurrentExe());
    }

    [Fact]
    public void A_Tampered_Update_Is_Rejected()
    {
        var update = WriteUpdate("tampered-content");
        // 标记文件里记录的是另一个内容的哈希
        WriteFlag("9.9.9", update, hash: Sha256Of("original-content"), size: new FileInfo(update).Length);

        var result = CreateApplier().TryApply(out var detail);

        Assert.Equal(PendingUpdateApplyResult.InvalidPendingUpdate, result);
        Assert.Contains("校验值", detail);
        Assert.Equal("old-version", ReadCurrentExe());
        Assert.False(File.Exists(_flagFilePath));
        Assert.False(File.Exists(update));
        Assert.Empty(_started);
    }

    [Fact]
    public void An_Update_With_The_Wrong_Size_Is_Rejected()
    {
        var update = WriteUpdate("new-version");
        WriteFlag("9.9.9", update, hash: Sha256(update), size: new FileInfo(update).Length + 1);

        var result = CreateApplier().TryApply(out var detail);

        Assert.Equal(PendingUpdateApplyResult.InvalidPendingUpdate, result);
        Assert.Contains("大小", detail);
        Assert.Equal("old-version", ReadCurrentExe());
    }

    [Fact]
    public void A_Legacy_Flag_Without_Hash_Is_Accepted_When_The_File_Matches_Its_Size()
    {
        // 旧版客户端写出的标记文件没有哈希字段
        var update = WriteUpdate("new-version");
        WriteFlag("9.9.9", update);

        var result = CreateApplier().TryApply(out _);

        Assert.Equal(PendingUpdateApplyResult.Applied, result);
        Assert.Equal("new-version", ReadCurrentExe());
    }

    [Fact]
    public void A_Missing_Update_File_Discards_The_Flag()
    {
        WriteFlag("9.9.9", Path.Combine(_updatesDirectory, "not-there.exe"));

        var result = CreateApplier().TryApply(out _);

        Assert.Equal(PendingUpdateApplyResult.InvalidPendingUpdate, result);
        Assert.False(File.Exists(_flagFilePath));
        Assert.Equal("old-version", ReadCurrentExe());
    }

    [Fact]
    public void A_Corrupted_Flag_Discards_The_Flag()
    {
        File.WriteAllText(_flagFilePath, "{ this is not json");

        var result = CreateApplier().TryApply(out _);

        Assert.Equal(PendingUpdateApplyResult.InvalidPendingUpdate, result);
        Assert.False(File.Exists(_flagFilePath));
        Assert.Equal("old-version", ReadCurrentExe());
    }

    [Fact]
    public void When_The_New_File_Cannot_Be_Written_The_Update_Is_Kept_For_The_Next_Start()
    {
        var update = WriteUpdate("new-version");
        WriteFlag("9.9.9", update, hash: Sha256(update));
        // 在半成品的位置放一个目录，模拟“安装目录不允许写入新文件”
        Directory.CreateDirectory(NewExePath);

        var result = CreateApplier().TryApply(out var detail);

        Assert.Equal(PendingUpdateApplyResult.Failed, result);
        Assert.False(string.IsNullOrWhiteSpace(detail));
        // 正式文件原封不动
        Assert.Equal("old-version", ReadCurrentExe());
        // 更新包和标记文件都还在，下次启动可以再试
        Assert.True(File.Exists(_flagFilePath));
        Assert.True(File.Exists(update));
        Assert.Empty(_started);
        Assert.Contains(_log, line => line.Contains("下次启动再试"));
    }

    [Fact]
    public void Half_Finished_Files_From_An_Interrupted_Update_Are_Cleaned_Up()
    {
        var update = WriteUpdate("new-version");
        WriteFlag("9.9.9", update, hash: Sha256(update));
        File.WriteAllText(OldExePath, "leftover from an interrupted update");
        File.WriteAllText(NewExePath, "half-written");

        var result = CreateApplier().TryApply(out _);

        Assert.Equal(PendingUpdateApplyResult.Applied, result);
        Assert.Equal("new-version", ReadCurrentExe());
        Assert.Equal("old-version", File.ReadAllText(OldExePath));
    }

    [Fact]
    public void Reading_A_Flag_Tolerates_Missing_Optional_Fields()
    {
        File.WriteAllText(_flagFilePath,
            "{\"updateFilePath\":\"C:/x/update.exe\",\"version\":\"1.2.3\"}");

        var pending = UpdateService.ReadPendingUpdate(_flagFilePath);

        Assert.NotNull(pending);
        Assert.Equal("1.2.3", pending!.Version);
        Assert.Null(pending.FileHash);
        Assert.Equal(0, pending.FileSize);
    }

    [Theory]
    // 缺少 updateFilePath、内容不是 JSON、或根本没有这个文件：都读不出待安装的更新
    [InlineData("{\"version\":\"1.2.3\"}")]
    [InlineData("not json")]
    [InlineData(null)]
    public void Reading_An_Unusable_Flag_Returns_Null(string? content)
    {
        if (content is not null)
        {
            File.WriteAllText(_flagFilePath, content);
        }

        Assert.Null(UpdateService.ReadPendingUpdate(_flagFilePath));
    }

    private PendingUpdateApplier CreateApplier(
        Func<string?>? currentExePath = null,
        Version? runningVersion = null) => new(
        _flagFilePath,
        currentExePath ?? (() => _currentExePath),
        startInfo => _started.Add(startInfo),
        path => _deletedLater.Add(path),
        message => _log.Add(message),
        runningVersion is null ? null : () => runningVersion);

    private string OldExePath => _currentExePath + ".old";

    private string NewExePath => _currentExePath + ".new";

    private string ReadCurrentExe()
    {
        using var stream = new FileStream(_currentExePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private string WriteUpdate(string content)
    {
        var path = Path.Combine(_updatesDirectory, "ParentControl-9.9.9.exe");
        File.WriteAllText(path, content);
        return path;
    }

    private void WriteFlag(string version, string updatePath, string? hash = null, long size = 0)
    {
        var data = new Dictionary<string, object>
        {
            ["version"] = version,
            ["updateFilePath"] = updatePath,
            ["targetExeName"] = "parentcontrol.exe",
            ["verified"] = true
        };
        if (hash is not null)
        {
            data["fileHash"] = hash;
        }
        if (size > 0)
        {
            data["fileSize"] = size;
        }

        File.WriteAllText(_flagFilePath, System.Text.Json.JsonSerializer.Serialize(data));
    }

    private static string Sha256(string path) => UpdateService.ComputeSha256(path);

    private static string Sha256Of(string content)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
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

/// <summary>
/// 延迟删除旧版本的命令要真的删得掉文件。删除命令不报错也不提示，
/// 写错了只会悄悄留下一个上百兆的旧文件，所以单独验证结果。
/// 这里会启动一个 cmd.exe，只用来删除临时目录里的文件。
/// </summary>
public class PendingUpdateCleanupTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"parentcontrol-cleanup-{Guid.NewGuid():N}");

    public PendingUpdateCleanupTests()
    {
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public async Task The_Delayed_Cleanup_Really_Deletes_The_Old_Copy()
    {
        var oldCopyPath = Path.Combine(_root, "parentcontrol.exe.old");
        File.WriteAllText(oldCopyPath, "old-version");

        PendingUpdateApplier.DeleteFileLater(oldCopyPath, 1);

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (File.Exists(oldCopyPath) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(250);
        }

        Assert.False(File.Exists(oldCopyPath));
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
