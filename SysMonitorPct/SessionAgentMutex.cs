namespace SysMonitorPct;

internal static class SessionAgentMutex
{
    public static string GetName(int sessionId) =>
        $@"Global\ParentControl.SessionAgent.{sessionId}";

    public static bool Exists(int sessionId)
    {
        if (Mutex.TryOpenExisting(GetName(sessionId), out var mutex))
        {
            mutex.Dispose();
            return true;
        }

        return false;
    }
}
