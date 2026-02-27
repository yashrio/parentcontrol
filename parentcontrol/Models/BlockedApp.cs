namespace parentcontrol.Models;

/// <summary>
/// 禁用的程序
/// </summary>
public class BlockedApp
{
    /// <summary>
    /// 程序名称（显示用）
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 进程名称（不含.exe）
    /// </summary>
    public string ProcessName { get; set; } = string.Empty;

    /// <summary>
    /// 可执行文件路径（可选，用于更精确匹配）
    /// </summary>
    public string? ExecutablePath { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 阻止次数
    /// </summary>
    public int BlockCount { get; set; }

    public override string ToString()
    {
        return $"{Name} ({ProcessName})";
    }
}
