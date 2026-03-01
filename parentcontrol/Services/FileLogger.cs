using Microsoft.Extensions.Logging;

namespace parentcontrol.Services;

/// <summary>
/// 文件日志提供程序
/// </summary>
public class FileLoggerProvider : ILoggerProvider
{
    private readonly string _logFile;
    private readonly object _lock = new();

    public FileLoggerProvider(string logFile)
    {
        _logFile = logFile;
    }

    public ILogger CreateLogger(string categoryName)
    {
        return new FileLogger(_logFile, categoryName, _lock);
    }

    public void Dispose() { }
}

/// <summary>
/// 文件日志器
/// </summary>
public class FileLogger : ILogger
{
    private readonly string _logFile;
    private readonly string _categoryName;
    private readonly object _lock;

    public FileLogger(string logFile, string categoryName, object lockObj)
    {
        _logFile = logFile;
        _categoryName = categoryName;
        _lock = lockObj;
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
            return;

        var message = formatter(state, exception);
        var logEntry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{logLevel}] [{_categoryName}] {message}";
        if (exception != null)
        {
            logEntry += Environment.NewLine + exception.ToString();
        }

        lock (_lock)
        {
            try
            {
                File.AppendAllText(_logFile, logEntry + Environment.NewLine);
            }
            catch
            {
                // 忽略写入错误
            }
        }
    }
}
