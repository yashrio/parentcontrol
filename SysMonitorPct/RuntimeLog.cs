namespace SysMonitorPct;

/// <summary>
/// Minimal runtime log for both Session 0 service and interactive session agent.
/// </summary>
internal static class RuntimeLog
{
    private static readonly object LockObject = new();

    public static void Write(string source, string message)
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "ParentControl",
                "logs");
            Directory.CreateDirectory(directory);

            var file = Path.Combine(directory, $"guard-{DateTime.Now:yyyyMMdd}.log");
            lock (LockObject)
            {
                File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{source}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Runtime diagnostics must never interfere with guard operation.
        }
    }
}
