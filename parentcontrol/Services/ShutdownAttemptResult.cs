namespace parentcontrol.Services;

/// <summary>
/// 一次关机尝试的结果。受理请求只说明 Windows 接受了关机要求，并不代表电脑已经关闭。
/// </summary>
public sealed record ShutdownAttemptResult(
    string Method,
    bool Accepted,
    int ErrorCode,
    string Detail)
{
    /// <summary>
    /// 系统已有关机或重启流程正在进行，此时无法发起新的关机。
    /// </summary>
    public const int ErrorShutdownInProgress = 1115;

    public bool IsShutdownInProgress => !Accepted && ErrorCode == ErrorShutdownInProgress;

    public static ShutdownAttemptResult AcceptedBy(string method) => new(method, true, 0, string.Empty);

    public static ShutdownAttemptResult Failed(string method, int errorCode, string detail) =>
        new(method, false, errorCode, detail);
}

public class ShutdownAttemptEventArgs : EventArgs
{
    public ShutdownAttemptResult Result { get; }

    public ShutdownAttemptEventArgs(ShutdownAttemptResult result)
    {
        Result = result ?? throw new ArgumentNullException(nameof(result));
    }
}
