using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ParentControl.Update.Tool;

/// <summary>
/// 版本信息生成工具
/// 用于生成 ParentControl 自动更新所需的 version.json 文件
/// </summary>
class Program
{
    static async Task<int> Main(string[] args)
    {
        Console.WriteLine("ParentControl Version Generator Tool");
        Console.WriteLine("====================================");
        Console.WriteLine();

        // 解析命令行参数
        var options = ParseArguments(args);

        if (options.ShowHelp || string.IsNullOrEmpty(options.Version) || string.IsNullOrEmpty(options.FilePath))
        {
            ShowUsage();
            return options.ShowHelp ? 0 : 1;
        }

        try
        {
            // 验证文件
            if (!File.Exists(options.FilePath))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"错误: 文件不存在: {options.FilePath}");
                Console.ResetColor();
                return 1;
            }

            var fileInfo = new FileInfo(options.FilePath);

            // 计算 SHA256 哈希
            Console.WriteLine($"正在计算文件哈希: {fileInfo.Name}");
            string fileHash = await ComputeSha256HashAsync(options.FilePath);
            Console.WriteLine($"SHA256: {fileHash}");
            Console.WriteLine($"文件大小: {FormatFileSize(fileInfo.Length)} ({fileInfo.Length} bytes)");
            Console.WriteLine();

            // 构建版本信息
            var versionInfo = new VersionInfo
            {
                Version = options.Version,
                MinimumVersion = options.MinVersion ?? options.Version,
                DownloadUrl = "/updates/parentcontrol.exe",
                Changelog = options.Changelog ?? string.Empty,
                FileSize = fileInfo.Length,
                FileHash = fileHash,
                ReleaseDate = options.ReleaseDate ?? DateTime.UtcNow,
                IsMandatory = options.IsMandatory
            };

            // 确定输出路径
            string outputPath = options.OutputDirectory ?? Directory.GetCurrentDirectory();
            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }

            string versionJsonPath = Path.Combine(outputPath, "version.json");

            // 序列化并保存
            var jsonOptions = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };

            string json = JsonSerializer.Serialize(versionInfo, jsonOptions);
            await File.WriteAllTextAsync(versionJsonPath, json);

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"版本信息已生成: {versionJsonPath}");
            Console.ResetColor();
            Console.WriteLine();

            // 显示生成的内容
            Console.WriteLine("生成的 version.json 内容:");
            Console.WriteLine("------------------------");
            Console.WriteLine(json);
            Console.WriteLine("------------------------");
            Console.WriteLine();

            // 提示后续操作
            Console.WriteLine("后续操作:");
            Console.WriteLine("1. 将更新文件复制到: ParentControl.Cloud.Server/wwwroot/updates/");
            Console.WriteLine("2. 将 version.json 复制到: ParentControl.Cloud.Server/wwwroot/updates/");
            Console.WriteLine();
            Console.WriteLine("完整命令:");
            Console.WriteLine($"  xcopy \"{options.FilePath}\" \"ParentControl.Cloud.Server\\wwwroot\\updates\\\" /Y");
            Console.WriteLine($"  xcopy \"{versionJsonPath}\" \"ParentControl.Cloud.Server\\wwwroot\\updates\\\" /Y");

            return 0;
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"错误: {ex.Message}");
            Console.ResetColor();
            return 1;
        }
    }

    /// <summary>
    /// 解析命令行参数
    /// </summary>
    private static CommandLineOptions ParseArguments(string[] args)
    {
        var options = new CommandLineOptions();

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];

            switch (arg.ToLower())
            {
                case "--help":
                case "-h":
                case "-?":
                    options.ShowHelp = true;
                    break;

                case "--version":
                case "-v":
                    if (i + 1 < args.Length)
                    {
                        options.Version = args[++i];
                    }
                    break;

                case "--min-version":
                case "-m":
                    if (i + 1 < args.Length)
                    {
                        options.MinVersion = args[++i];
                    }
                    break;

                case "--file":
                case "-f":
                    if (i + 1 < args.Length)
                    {
                        options.FilePath = args[++i];
                    }
                    break;

                case "--changelog":
                case "-c":
                    if (i + 1 < args.Length)
                    {
                        options.Changelog = args[++i];
                    }
                    break;

                case "--mandatory":
                    options.IsMandatory = true;
                    break;

                case "--output":
                case "-o":
                    if (i + 1 < args.Length)
                    {
                        options.OutputDirectory = args[++i];
                    }
                    break;

                case "--date":
                case "-d":
                    if (i + 1 < args.Length && DateTime.TryParse(args[++i], out var date))
                    {
                        options.ReleaseDate = date;
                    }
                    break;
            }
        }

        return options;
    }

    /// <summary>
    /// 显示使用说明
    /// </summary>
    private static void ShowUsage()
    {
        Console.WriteLine("用法:");
        Console.WriteLine("  ParentControl.Update.Tool [选项]");
        Console.WriteLine();
        Console.WriteLine("选项:");
        Console.WriteLine("  -v, --version <VERSION>       版本号 (必需) 例如: 1.0.2");
        Console.WriteLine("  -m, --min-version <VERSION>   最低兼容版本 (可选, 默认与版本相同)");
        Console.WriteLine("  -f, --file <PATH>             要发布的文件路径 (必需)");
        Console.WriteLine("  -c, --changelog <TEXT>        更新日志 (可选)");
        Console.WriteLine("      --mandatory               标记为强制更新 (可选)");
        Console.WriteLine("  -o, --output <DIR>            输出目录 (可选, 默认当前目录)");
        Console.WriteLine("  -d, --date <DATE>             发布日期 (可选, 默认当前时间)");
        Console.WriteLine("  -h, --help                    显示帮助信息");
        Console.WriteLine();
        Console.WriteLine("示例:");
        Console.WriteLine("  ParentControl.Update.Tool -v 1.0.2 -f ..\\parentcontrol.exe -c \"修复Bug，优化性能\"");
        Console.WriteLine();
        Console.WriteLine("  ParentControl.Update.Tool -v 2.0.0 -m 1.5.0 -f ..\\parentcontrol.exe -c \"重大更新，新增功能\" --mandatory -o ..\\updates");
        Console.WriteLine();
        Console.WriteLine("输出文件:");
        Console.WriteLine("  version.json - 包含版本信息、文件哈希、更新日志等");
    }

    /// <summary>
    /// 计算文件的 SHA256 哈希
    /// </summary>
    private static async Task<string> ComputeSha256HashAsync(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = await sha256.ComputeHashAsync(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// 格式化文件大小
    /// </summary>
    private static string FormatFileSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }
}

/// <summary>
/// 命令行选项
/// </summary>
public class CommandLineOptions
{
    public bool ShowHelp { get; set; }
    public string? Version { get; set; }
    public string? MinVersion { get; set; }
    public string? FilePath { get; set; }
    public string? Changelog { get; set; }
    public bool IsMandatory { get; set; }
    public string? OutputDirectory { get; set; }
    public DateTime? ReleaseDate { get; set; }
}

/// <summary>
/// 版本信息模型
/// </summary>
public class VersionInfo
{
    public string Version { get; set; } = string.Empty;
    public string MinimumVersion { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string Changelog { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string FileHash { get; set; } = string.Empty;
    public DateTime ReleaseDate { get; set; }
    public bool IsMandatory { get; set; }
}
