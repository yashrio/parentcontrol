using parentcontrol.Services;
using Xunit;

namespace parentcontrol.Tests;

public class InstalledAppCatalogTests : IDisposable
{
    // 测试里用临时的“开始菜单”目录，不会读取这台电脑真实的开始菜单。
    private readonly string _root;
    private readonly string _commonPrograms;
    private readonly string _userPrograms;
    private readonly List<DateTime> _clock;

    public InstalledAppCatalogTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"parentcontrol-app-catalog-{Guid.NewGuid():N}");
        _commonPrograms = Path.Combine(_root, "common", "Programs");
        _userPrograms = Path.Combine(_root, "user", "Programs");
        Directory.CreateDirectory(_commonPrograms);
        Directory.CreateDirectory(_userPrograms);
        _clock = new List<DateTime> { new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc) };
    }

    [Fact]
    public void Finds_Shortcuts_Recursively_And_Reports_Category()
    {
        CreateShortcut(_commonPrograms, "微信.lnk");
        CreateShortcut(_commonPrograms, Path.Combine("腾讯软件", "QQ.lnk"));
        CreateShortcut(_userPrograms, Path.Combine("办公", "Office", "Word.lnk"));
        // 不是快捷方式的文件不进入列表
        File.WriteAllText(Path.Combine(_commonPrograms, "官网.url"), "[InternetShortcut]");

        var names = CreateCatalog().GetEntries()
            .Select(entry => $"{entry.Category}|{entry.Name}")
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(new[] { "|微信", "办公|Word", "腾讯软件|QQ" }, names);
    }

    [Fact]
    public void Id_Is_Stable_And_Does_Not_Reveal_The_Path()
    {
        var shortcut = CreateShortcut(_commonPrograms, "记事本.lnk");

        var entry = Assert.Single(CreateCatalog().GetEntries());

        Assert.Equal(16, entry.Id.Length);
        Assert.Equal(InstalledAppCatalog.GetId(shortcut), entry.Id);
        Assert.Equal(entry.Id, CreateCatalog().GetEntries()[0].Id);
        Assert.DoesNotContain(shortcut, entry.Id, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(entry.Id, CreateCatalog().Find(entry.Id.ToLowerInvariant())!.Id);
    }

    [Fact]
    public void System_Tools_And_Uninstallers_Are_Left_Out()
    {
        CreateShortcut(_commonPrograms, Path.Combine("System Tools", "Task Manager.lnk"));
        CreateShortcut(_commonPrograms, Path.Combine("Administrative Tools", "注册表编辑器.lnk"));
        CreateShortcut(_commonPrograms, Path.Combine("Windows Tools", "服务.lnk"));
        CreateShortcut(_commonPrograms, Path.Combine("Startup", "自启动程序.lnk"));
        CreateShortcut(_commonPrograms, "卸载 示例软件.lnk");
        CreateShortcut(_userPrograms, "Uninstall Example App.lnk");
        CreateShortcut(_userPrograms, "Example App.lnk");

        var entry = Assert.Single(CreateCatalog().GetEntries());

        Assert.Equal("Example App", entry.Name);
    }

    [Fact]
    public void Same_App_In_Both_Locations_Is_Listed_Once()
    {
        CreateShortcut(_commonPrograms, Path.Combine("工具", "示例.lnk"));
        CreateShortcut(_userPrograms, Path.Combine("工具", "示例.lnk"));

        var entry = Assert.Single(CreateCatalog().GetEntries());

        Assert.Equal(Path.Combine(_commonPrograms, "工具", "示例.lnk"), entry.ShortcutPath);
    }

    [Fact]
    public void Entries_Are_Cached_Until_The_Cache_Expires()
    {
        var catalog = CreateCatalog();
        Assert.Empty(catalog.GetEntries());

        CreateShortcut(_commonPrograms, "新安装.lnk");
        // 缓存期内不重新扫描
        Assert.Empty(catalog.GetEntries());

        _clock[0] = _clock[0].Add(InstalledAppCatalog.CacheDuration);
        Assert.Single(catalog.GetEntries());
    }

    [Fact]
    public void Only_Shortcuts_Inside_The_Start_Menu_Can_Be_Launched()
    {
        var inside = CreateShortcut(_commonPrograms, Path.Combine("工具", "示例.lnk"));
        var outside = CreateShortcut(Path.Combine(_root, "outside"), "示例.lnk");
        var catalog = CreateCatalog();

        Assert.True(catalog.IsShortcutPathAllowed(inside));
        Assert.True(catalog.IsShortcutPathAllowed(Path.Combine(_userPrograms, "其它.lnk")));
        Assert.False(catalog.IsShortcutPathAllowed(outside));
        Assert.False(catalog.IsShortcutPathAllowed(_commonPrograms + "副本\\示例.lnk"));
        Assert.False(catalog.IsShortcutPathAllowed(Path.Combine(_commonPrograms, "说明.txt")));
        Assert.False(catalog.IsShortcutPathAllowed("   "));
        Assert.False(catalog.IsShortcutPathAllowed(null));
    }

    [Fact]
    public void Missing_Directories_Produce_An_Empty_List()
    {
        var catalog = new InstalledAppCatalog(new[] { Path.Combine(_root, "不存在") }, () => DateTime.Now);

        Assert.Empty(catalog.GetEntries());
        Assert.Null(catalog.Find("any"));
    }

    private InstalledAppCatalog CreateCatalog() =>
        new(new[] { _commonPrograms, _userPrograms }, () => _clock[0].ToLocalTime());

    private static string CreateShortcut(string root, string relativePath)
    {
        var path = Path.Combine(root, relativePath);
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
