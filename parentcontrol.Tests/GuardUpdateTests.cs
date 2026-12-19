using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using parentcontrol.Services;
using Xunit;
// 客户端自己也有一个叫 MonitorService 的类，这里给守护服务的那个起别名
using GuardMonitorService = SysMonitorPct.MonitorService;
using GuardPaths = SysMonitorPct.GuardPaths;
using GuardLogger = Microsoft.Extensions.Logging.ILogger<SysMonitorPct.MonitorService>;
using BuildIdentity = SysMonitorPct.BuildIdentity;

namespace parentcontrol.Tests;

/// <summary>
/// 守护服务（SysMonitorPct 的 MonitorService）和客户端更新器（PendingUpdateApplier）放在一起的演练。
///
/// 这里用的是真实的守护服务类（源文件直接编进测试工程）和真实的更新器，只把这几样换成临时的：
/// 文件位置（临时目录）、启动进程（只记录、不真启动）、运行日志（只记录）、
/// 以及“读程序文件的版本”——大多数用例里由测试指定每个文件是哪个版本，另有两条例外专门验证真实的读取。
/// 所以它不会碰这台电脑上真实的守护服务、它的备份目录，也不会运行 parentcontrol.exe。
///
/// 背景：守护服务的文件监控器从建仓库第一天就有。它看到程序文件被改名，会用自己的备份恢复；
/// 而更新器安装新版本时也要给运行中的程序改名。更新器原来在改名后立刻删掉更新标记，
/// 监控器处理到这条事件时标记已经不在，就把刚装好的新版本当成“被破坏”盖回旧版本，再把旧版本启动起来。
/// 两者此前从来没有放在一起测过。
/// </summary>
public sealed class GuardUpdateTests : IDisposable
{
    private const string ClientProduct = "parentcontrol";
    private static readonly Version OldVersion = new(1, 0, 0);
    private static readonly Version NewVersion = new(9, 9, 9);

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"parentcontrol-guard-{Guid.NewGuid():N}");
    private readonly string _target;
    private readonly string _backup;
    private readonly string _updatesDirectory;
    private readonly string _flagPath;
    private readonly RecordingLogger _guardLog = new();
    private readonly List<ProcessStartInfo> _guardStarts = new();
    private readonly List<string> _runtimeLog = new();
    private readonly Dictionary<string, BuildIdentity> _identitiesByContent = new();

    public GuardUpdateTests()
    {
        var appDirectory = Path.Combine(_root, "app");
        _updatesDirectory = Path.Combine(_root, "data", "Updates");
        Directory.CreateDirectory(appDirectory);
        Directory.CreateDirectory(_updatesDirectory);
        _target = Path.Combine(appDirectory, "parentcontrol.exe");
        _backup = Path.Combine(_root, "data", "Backup", "parentcontrol.exe");
        _flagPath = Path.Combine(_updatesDirectory, "update.pending");

        // “已经装好的旧版本”：一个真的 Windows 程序文件
        File.Copy(SystemTool("notepad.exe"), _target);
        Register(_target, OldVersion);
    }

    [Fact]
    public async Task A_Legitimate_Update_Must_Not_Be_Undone_By_The_Guard()
    {
        // 开机时的顺序：守护服务先起来（它负责把客户端拉起来），这时它手里的备份是旧版本
        using var guard = CreateGuard();
        var oldHash = ContentHash(_target);

        // 新版本已经下载好、校验通过，等着安装
        var package = StagePackage(SystemTool("calc.exe"));

        var applyLog = new List<string>();
        var clientStarts = new List<ProcessStartInfo>();
        var result = new PendingUpdateApplier(
            _flagPath, () => _target, clientStarts.Add, _ => { }, applyLog.Add).TryApply(out var detail);

        await SettleAsync(guard);

        var afterHash = ContentHash(_target);
        var afterState = afterHash == package.Hash ? "新版本（正确）"
            : afterHash == oldHash ? "旧版本——被守护服务恢复回去了"
            : "另一个文件";
        Assert.True(afterHash == package.Hash && !RestoredAnything,
            $"更新器报告 {result}（{detail}），程序文件最后是：{afterState}。" +
            $"客户端启动次数 {clientStarts.Count}，守护服务启动次数 {_guardStarts.Count}。" +
            $"更新器日志：[{string.Join(" | ", applyLog)}] 守护服务日志：[{string.Join(" | ", _guardLog.Lines)}]");
        Assert.Equal(PendingUpdateApplyResult.Applied, result);
        Assert.Single(clientStarts);
        // 标记和更新包还在：新版本启动之前它们必须在
        Assert.True(File.Exists(_flagPath));
        Assert.True(File.Exists(package.Path));

        // 新版本第一次启动：它发现“标记里的版本就是自己”，清掉标记和更新包
        var confirm = new PendingUpdateApplier(
            _flagPath, () => _target, _ => { }, _ => { }, _ => { }, () => NewVersion);
        Assert.Equal(PendingUpdateApplyResult.AlreadyApplied, confirm.TryApply(out _));
        Assert.False(File.Exists(_flagPath));
        Assert.False(File.Exists(package.Path));

        // 守护服务的例行检查：不恢复，并把备份更新成新版本（以后恢复时不会回到旧版本）
        guard.PerformCheck();
        Assert.False(RestoredAnything);
        Assert.Equal(package.Hash, ContentHash(_target));
        Assert.Equal(package.Hash, ContentHash(_backup));
    }

    [Fact]
    public async Task An_Update_By_An_Older_Client_That_Removed_The_Flag_Early_Is_Still_Kept()
    {
        // 修复之前的客户端就是这样的：换完文件立刻删掉更新标记，然后才启动新版本
        using var guard = CreateGuard();
        var package = StagePackage(SystemTool("calc.exe"));
        var apply = new PendingUpdateApplier(
            _flagPath, () => _target,
            // 更新器换完文件、要启动新版本的那一刻：把标记和更新包删掉，模拟旧客户端
            _ => RemoveFlagAndPackage(package),
            _ => { }, _ => { });

        var result = apply.TryApply(out _);
        await SettleAsync(guard);

        Assert.Equal(PendingUpdateApplyResult.Applied, result);
        Assert.Equal(package.Hash, ContentHash(_target));
        Assert.False(RestoredAnything);
        Assert.Empty(_guardStarts);
        Assert.Equal(package.Hash, ContentHash(_backup));
    }

    [Fact]
    public async Task A_Missing_Program_File_Is_Restored_And_Started()
    {
        using var guard = CreateGuard();
        var oldHash = ContentHash(_target);

        File.Delete(_target);
        await SettleAsync(guard);

        Assert.Equal(oldHash, ContentHash(_target));
        Assert.True(RestoredAnything);
        Assert.Single(_guardStarts);
    }

    [Fact]
    public async Task A_Program_File_Replaced_By_Something_Else_Is_Restored()
    {
        using var guard = CreateGuard();
        var oldHash = ContentHash(_target);

        // 另一个程序冒名顶替（文件在，但读不出客户端的版本）
        File.Copy(SystemTool("calc.exe"), _target, overwrite: true);
        await SettleAsync(guard);

        Assert.Equal(oldHash, ContentHash(_target));
        Assert.True(RestoredAnything);
        Assert.Single(_guardStarts);
    }

    [Fact]
    public async Task An_Older_Client_Build_Is_Not_Accepted()
    {
        using var guard = CreateGuard();
        var oldHash = ContentHash(_target);

        File.Copy(SystemTool("calc.exe"), _target, overwrite: true);
        Register(_target, new Version(0, 9, 0));
        await SettleAsync(guard);

        Assert.Equal(oldHash, ContentHash(_target));
        Assert.True(RestoredAnything);
        Assert.Single(_guardStarts);
    }

    [Fact]
    public async Task While_An_Update_Is_Pending_The_Guard_Does_Not_Touch_The_Files()
    {
        using var guard = CreateGuard();
        var package = StagePackage(SystemTool("calc.exe"));
        var oldHash = ContentHash(_target);

        // 更新器换文件的一瞬间：正式文件名暂时是空的
        File.Delete(_target);

        // 标记刚写不久：例行检查直接等
        guard.PerformCheck();
        // 标记写了一阵了：例行检查和文件事件都不会去恢复
        File.SetLastWriteTime(_flagPath, DateTime.Now.AddSeconds(-30));
        guard.PerformCheck();
        guard.RecoverTargetIfNeeded();
        await SettleAsync(guard);

        Assert.False(File.Exists(_target));
        Assert.False(RestoredAnything);
        Assert.Empty(_guardStarts);
        Assert.Equal(oldHash, ContentHash(_backup));
        Assert.True(File.Exists(_flagPath));
        Assert.True(File.Exists(package.Path));
    }

    [Fact]
    public void An_Update_That_Never_Finishes_Is_Given_Up()
    {
        using var guard = CreateGuard();
        StagePackage(SystemTool("calc.exe"));
        var oldHash = ContentHash(_target);
        File.Delete(_target);

        // 更新器中途没了，标记一直留着：超过两分钟就放弃这次更新
        File.SetLastWriteTime(_flagPath, DateTime.Now.AddMinutes(-3));
        guard.PerformCheck();

        Assert.False(File.Exists(_flagPath));
        Assert.Equal(oldHash, ContentHash(_target));
        Assert.True(RestoredAnything);
        Assert.Single(_guardStarts);
    }

    [Fact]
    public void PerformCheck_Cleans_Up_A_Flag_For_A_Version_That_Is_Already_Installed()
    {
        using var guard = CreateGuard();
        var package = StagePackage(SystemTool("calc.exe"));

        // 新版本已经在磁盘上（比如更新器换完文件后，新版本还没来得及启动）
        File.Copy(package.Path, _target, overwrite: true);
        // 标记刚写出来的十秒内守护服务刻意不去动它（防着撞上正在写它的下载器）
        File.SetLastWriteTime(_flagPath, DateTime.Now.AddSeconds(-30));
        guard.PerformCheck();

        Assert.False(File.Exists(_flagPath));
        Assert.False(File.Exists(package.Path));
        Assert.Equal(package.Hash, ContentHash(_target));
        Assert.False(RestoredAnything);
    }

    [Fact]
    public void PerformCheck_Keeps_The_Backup_Up_To_Date_With_The_Installed_Version()
    {
        using var guard = CreateGuard();
        var installed = InstallNewVersion();

        // 新版本装到了被保护的程序文件名下（没有留下更新标记）
        File.Copy(installed.Path, _target, overwrite: true);
        guard.PerformCheck();
        guard.PerformCheck();

        Assert.Equal(installed.Hash, ContentHash(_backup));
        // 备份已经是新版本后不再重复复制
        Assert.Equal(1, _runtimeLog.Count(line => line.Contains("Backup updated")));
        Assert.False(RestoredAnything);
    }

    [Fact]
    public void The_Real_Reader_Reads_The_Actual_Client_Build()
    {
        // 用守护服务真实的读法读测试输出目录里真实的客户端程序集：
        // 读出来的版本要和客户端自己报告的版本一致，否则守护服务会把新版本认成“别的程序”
        var clientAssembly = typeof(UpdateService).Assembly.Location;
        Assert.False(string.IsNullOrEmpty(clientAssembly), "the client assembly must have a file on disk");

        var identity = CreateReaderGuard().Read(clientAssembly);

        Assert.NotNull(identity);
        Assert.Equal(UpdateService.CurrentVersion, identity.Value.Version);
        Assert.Contains("parentcontrol", identity.Value.Product, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_Real_Reader_Reads_A_Running_Program_Image()
    {
        // 更新装好、新版本已经在运行时，守护服务也要能读出它的版本
        var running = Path.Combine(_root, "running.exe");
        File.Copy(SystemTool("notepad.exe"), running);
        using var process = Process.Start(new ProcessStartInfo(running) { UseShellExecute = false, CreateNoWindow = true })!;
        try
        {
            var identity = CreateReaderGuard().Read(running);

            Assert.NotNull(identity);
            Assert.NotEqual(new Version(0, 0), identity.Value.Version);
        }
        finally
        {
            TryKill(process);
        }
    }

    /// <summary>守护服务有没有用过备份恢复程序文件。</summary>
    private bool RestoredAnything => _guardLog.Lines.Any(line => line.Contains("从备份恢复"));

    private void RemoveFlagAndPackage((string Path, string Hash, long Size) package)
    {
        File.Delete(_flagPath);
        File.Delete(package.Path);
    }

    private TestGuard CreateGuard() => new(
        _guardLog,
        new GuardPaths
        {
            TargetExePath = _target,
            BackupPath = _backup,
            PendingUpdateFlagPath = _flagPath,
        },
        _guardStarts.Add,
        (source, message) => _runtimeLog.Add($"[{source}] {message}"),
        IdentityOf);

    /// <summary>只用守护服务真实的“读程序文件版本”，不装文件监控器。</summary>
    private TestGuard CreateReaderGuard()
    {
        var probeDirectory = Path.Combine(_root, "reader-probe");
        Directory.CreateDirectory(probeDirectory);
        return new TestGuard(
            true,
            new GuardPaths
            {
                TargetExePath = Path.Combine(probeDirectory, "parentcontrol.exe"),
                BackupPath = Path.Combine(probeDirectory, "parentcontrol.exe.backup"),
                PendingUpdateFlagPath = Path.Combine(probeDirectory, "update.pending"),
            },
            _ => null);
    }

    /// <summary>测试指定“哪个文件内容是哪个版本”：按文件内容的哈希查。</summary>
    private BuildIdentity? IdentityOf(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        return _identitiesByContent.TryGetValue(ContentHash(path), out var identity) ? identity : null;
    }

    private void Register(string path, Version version, string product = ClientProduct) =>
        _identitiesByContent[ContentHash(path)] = new BuildIdentity(version, $"{product}.dll|{product}.dll");

    /// <summary>放一个“新版本”的程序文件，登记它的版本。</summary>
    private (string Path, string Hash, long Size) InstallNewVersion(string fileName = "new-build.exe")
    {
        var path = Path.Combine(_root, fileName);
        File.Copy(SystemTool("calc.exe"), path, overwrite: true);
        Register(path, NewVersion);
        return (path, ContentHash(path), new FileInfo(path).Length);
    }

    private (string Path, string Hash, long Size) StagePackage(string sourceFile)
    {
        var package = InstallNewVersion(Path.Combine(_updatesDirectory, "ParentControl-9.9.9.exe"));

        File.WriteAllText(_flagPath, System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["version"] = NewVersion.ToString(3),
            ["updateFilePath"] = package.Path,
            ["fileHash"] = package.Hash,
            ["fileSize"] = package.Size,
            ["targetExeName"] = "parentcontrol.exe",
            ["verified"] = true,
        }));

        return package;
    }

    /// <summary>等到文件监控器排定的检查做完，并且之后没有新的检查再被排定。</summary>
    private static async Task SettleAsync(TestGuard guard)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var scheduled = guard.RecoveryCheckTask;
            await scheduled;
            await Task.Delay(150);
            if (ReferenceEquals(scheduled, guard.RecoveryCheckTask))
            {
                return;
            }
        }

        Assert.Fail("守护服务的检查一直没停下来");
    }

    private static string ContentHash(string path) => UpdateService.ComputeSha256(path);

    private static string SystemTool(string name) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), name);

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
            // 临时目录还被占用时留给系统清理
        }
    }

    /// <summary>
    /// 真实的守护服务，只是“读程序文件的版本”换成测试给的；检查前的等待缩短，恢复不受最小间隔限制。
    /// </summary>
    private sealed class TestGuard : GuardMonitorService
    {
        private readonly bool _useRealReader;
        private readonly Func<string, BuildIdentity?> _reads;

        public TestGuard(
            GuardLogger logger,
            GuardPaths paths,
            Action<ProcessStartInfo> startProcess,
            Action<string, string> runtimeLog,
            Func<string, BuildIdentity?> reads,
            bool useRealReader = false)
            : base(logger, paths, startProcess, runtimeLog)
        {
            _useRealReader = useRealReader;
            _reads = reads;
            RecoveryDelaySeconds = 0.2;
            MinRestoreIntervalSeconds = 0;
        }

        /// <summary>只用来调真实的读取。</summary>
        public TestGuard(bool useRealReader, GuardPaths paths, Func<string, BuildIdentity?> reads)
            : this(NullLogger<GuardMonitorService>.Instance, paths, _ => { }, (_, _) => { }, reads, useRealReader)
        {
        }

        public BuildIdentity? Read(string path) => ReadBuildIdentity(path);

        protected override BuildIdentity? ReadBuildIdentity(string path) =>
            _useRealReader ? base.ReadBuildIdentity(path) : _reads(path);
    }

    /// <summary>把守护服务的日志连同时间点记下来，失败时能看出谁在什么时候做了什么。</summary>
    private sealed class RecordingLogger : GuardLogger
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        public List<string> Lines { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Lines.Add($"+{_clock.ElapsedMilliseconds}ms {formatter(state, exception)}");
    }
}
