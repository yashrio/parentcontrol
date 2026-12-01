using System.Globalization;
using System.Management;

namespace SysMonitorPct;

internal static class AgentProcessLocator
{
    public static bool IsRunning(int sessionId)
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT CommandLine, SessionId FROM Win32_Process WHERE Name = 'SysMonitorPct.exe'");

        foreach (var process in searcher.Get())
        {
            var processSession = Convert.ToInt32(process["SessionId"], CultureInfo.InvariantCulture);
            if (processSession != sessionId)
            {
                continue;
            }

            var commandLine = process["CommandLine"] as string;
            if (commandLine?.Contains("--session-agent", StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }
        }

        return false;
    }
}
