using Microsoft.Extensions.Logging;

namespace ParentControl.Cloud.Server;

/// <summary>
/// 文件日志提供程序
/// </summary>
public class ServerFileLoggerProvider : ILoggerProvider
{
    private readonly string _logFile;
    private readonly object _lock = new();

    public ServerFileLoggerProvider(string logFile)
    {
        _logFile = logFile;
    }

    public ILogger CreateLogger(string categoryName)
    {
        return new ServerFileLogger(_logFile, categoryName, _lock);
    }

    public void Dispose() { }
}

/// <summary>
/// 文件日志器
/// </summary>
public class ServerFileLogger : ILogger
{
    private readonly string _logFile;
    private readonly string _categoryName;
    private readonly object _lock;

    public ServerFileLogger(string logFile, string categoryName, object lockObj)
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
        var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
        var logEntry = string.Format("[{0}] [{1}] [{2}] {3}", timestamp, logLevel, _categoryName, message);
        
        if (exception != null)
        {
            logEntry = logEntry + Environment.NewLine + exception.ToString();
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
