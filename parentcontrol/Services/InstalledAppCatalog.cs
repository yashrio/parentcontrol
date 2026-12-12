using System.Security.Cryptography;
using System.Text;

namespace parentcontrol.Services;

/// <summary>
/// 开始菜单里的一个应用。ShortcutPath 只在电脑本机使用，不对外上报。
/// </summary>
public sealed record InstalledAppEntry(string Id, string Name, string Category, string ShortcutPath);

/// <summary>
/// 扫描开始菜单里的快捷方式，得到这台电脑上的应用列表。
/// 网页只拿到 Id、名称和分类；启动时由电脑按 Id 找回本机的快捷方式。
/// </summary>
public sealed class InstalledAppCatalog
{
    /// <summary>
    /// 不对外显示的系统文件夹。这里用的是磁盘上的名字，不随系统语言变化。
    /// </summary>
    private static readonly HashSet<string> ExcludedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Startup",
        "Administrative Tools",
        "Windows Tools",
        "System Tools",
        "Maintenance",
        "Windows PowerShell"
    };

    private static readonly string[] ExcludedNameFragments = { "卸载", "uninstall" };

    /// <summary>
    /// 应用列表很少变化，扫描结果的缓存时间。
    /// </summary>
    public static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private readonly string[] _programsDirectories;
    private readonly Func<DateTime> _nowProvider;
    private readonly object _syncRoot = new();
    private List<InstalledAppEntry> _entries = new();
    private DateTime _scannedAtUtc = DateTime.MinValue;

    public InstalledAppCatalog(IEnumerable<string>? programsDirectories = null, Func<DateTime>? nowProvider = null)
    {
        _programsDirectories = (programsDirectories ?? GetDefaultProgramsDirectories())
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .ToArray();
        _nowProvider = nowProvider ?? (() => DateTime.Now);
    }

    /// <summary>
    /// 所有用户和当前用户的开始菜单“程序”目录。
    /// </summary>
    private static IEnumerable<string> GetDefaultProgramsDirectories() =>
        new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu)
            }
            .Where(path => !string.IsNullOrEmpty(path))
            .Select(path => Path.Combine(path, "Programs"));

    /// <summary>
    /// 应用列表。缓存过期后会在下一次读取时重新扫描。
    /// </summary>
    public IReadOnlyList<InstalledAppEntry> GetEntries()
    {
        lock (_syncRoot)
        {
            var nowUtc = _nowProvider().ToUniversalTime();
            if (_scannedAtUtc != DateTime.MinValue && nowUtc - _scannedAtUtc < CacheDuration)
            {
                return _entries;
            }

            _entries = Scan(_programsDirectories);
            _scannedAtUtc = nowUtc;
            return _entries;
        }
    }

    /// <summary>
    /// 按 Id 查找应用。
    /// </summary>
    public InstalledAppEntry? Find(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId))
        {
            return null;
        }

        var id = appId.Trim();
        return GetEntries().FirstOrDefault(entry =>
            string.Equals(entry.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 路径是否位于开始菜单的“程序”目录之内。启动前用它确认 Id 对应的仍是本机扫描到的快捷方式。
    /// </summary>
    public bool IsShortcutPathAllowed(string? shortcutPath)
    {
        if (string.IsNullOrWhiteSpace(shortcutPath))
        {
            return false;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(shortcutPath);
        }
        catch (Exception)
        {
            return false;
        }

        if (!string.Equals(Path.GetExtension(fullPath), ".lnk", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return _programsDirectories.Any(root =>
            fullPath.StartsWith(
                Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 由快捷方式的完整路径算出稳定的应用 Id，不包含路径信息。
    /// </summary>
    public static string GetId(string shortcutPath) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            Path.GetFullPath(shortcutPath).ToUpperInvariant())))[..16];

    private static List<InstalledAppEntry> Scan(IEnumerable<string> programsDirectories)
    {
        var entries = new List<InstalledAppEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in programsDirectories)
        {
            IEnumerable<string> shortcuts;
            try
            {
                if (!Directory.Exists(root))
                {
                    continue;
                }

                shortcuts = Directory.EnumerateFiles(root, "*.lnk", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true
                }).ToList();
            }
            catch (Exception)
            {
                continue;
            }

            foreach (var shortcut in shortcuts)
            {
                InstalledAppEntry? entry;
                try
                {
                    entry = CreateEntry(root, shortcut);
                }
                catch (Exception)
                {
                    continue;
                }

                // 两处目录里可能有同一个应用，保留先扫描到的那个。
                if (entry is null || !seen.Add($"{entry.Category}\\{entry.Name}"))
                {
                    continue;
                }

                entries.Add(entry);
            }
        }

        return entries;
    }

    private static InstalledAppEntry? CreateEntry(string root, string shortcut)
    {
        var fullPath = Path.GetFullPath(shortcut);
        var relativePath = Path.GetRelativePath(root, fullPath);
        var segments = relativePath.Split(
            Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        // 直接放在“程序”目录下的没有分类。
        var category = segments.Length > 1 ? segments[0] : string.Empty;
        var name = Path.GetFileNameWithoutExtension(fullPath);
        if (ExcludedFolders.Contains(category) || IsExcludedName(name))
        {
            return null;
        }

        return new InstalledAppEntry(GetId(fullPath), name, category, fullPath);
    }

    private static bool IsExcludedName(string name) =>
        ExcludedNameFragments.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase));
}
