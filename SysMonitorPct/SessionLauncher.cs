using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SysMonitorPct;

/// <summary>
/// Starts a process in an interactive user session from the LocalSystem service.
/// </summary>
internal static class SessionLauncher
{
    private const int WTS_ACTIVE = 0; // WTS_CONNECTSTATE_CLASS.WTSActive
    private const uint TOKEN_ASSIGN_PRIMARY = 0x0001;
    private const uint TOKEN_DUPLICATE = 0x0002;
    private const uint TOKEN_IMPERSONATE = 0x0004;
    private const uint TOKEN_QUERY = 0x0008;
    private const uint SecurityImpersonation = 2;
    private const uint TokenPrimary = 1;
    private const uint CreateUnicodeEnvironment = 0x00000400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public int cb;
        public string lpReserved;
        public string lpDesktop;
        public string lpTitle;
        public uint dwX;
        public uint dwY;
        public uint dwXSize;
        public uint dwYSize;
        public uint dwXCountChars;
        public uint dwYCountChars;
        public uint dwFillAttribute;
        public uint dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public int dwProcessId;
        public int dwThreadId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WTS_SESSION_INFO
    {
        public int SessionId;
        public IntPtr pWinStationName;
        public int State;
    }

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSEnumerateSessions(
        IntPtr hServer, uint Reserved, uint Version, out IntPtr ppSessionInfo, out int pCount);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr pMemory);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern uint WTSGetActiveConsoleSessionId();

    [DllImport("wtsapi32.dll", SetLastError = true, ExactSpelling = true)]
    private static extern bool WTSQueryUserToken(uint sessionId, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DuplicateTokenEx(
        IntPtr existingToken, uint desiredAccess, IntPtr tokenAttributes,
        uint impersonationLevel, uint tokenType, out IntPtr newToken);

    [DllImport("userenv.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateEnvironmentBlock(out IntPtr environment, IntPtr token, bool inheritExisting);

    [DllImport("userenv.dll", SetLastError = true)]
    private static extern bool DestroyEnvironmentBlock(IntPtr environment);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessAsUser(
        IntPtr token, string applicationName, string commandLine, IntPtr processAttributes,
        IntPtr threadAttributes, bool inheritHandles, uint creationFlags, IntPtr environment,
        string currentDirectory, ref STARTUPINFO startupInfo, out PROCESS_INFORMATION processInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    public static IReadOnlyList<int> GetActiveInteractiveSessionIds()
    {
        var sessions = new List<int>();
        if (!WTSEnumerateSessions(IntPtr.Zero, 0, 1, out var sessionBuffer, out var sessionCount))
        {
            var consoleSession = WTSGetActiveConsoleSessionId();
            if (consoleSession != 0xFFFFFFFF)
            {
                sessions.Add(unchecked((int)consoleSession));
            }
            return sessions;
        }

        try
        {
            var structureSize = Marshal.SizeOf<WTS_SESSION_INFO>();
            for (var i = 0; i < sessionCount; i++)
            {
                var session = Marshal.PtrToStructure<WTS_SESSION_INFO>(sessionBuffer + i * structureSize);
                if (session.State == WTS_ACTIVE)
                {
                    sessions.Add(session.SessionId);
                }
            }
        }
        finally
        {
            WTSFreeMemory(sessionBuffer);
        }

        return sessions;
    }

    public static bool StartAgent(int sessionId, out uint errorCode)
    {
        errorCode = 0;
        var agentPath = Process.GetCurrentProcess().MainModule?.FileName;
        if (string.IsNullOrWhiteSpace(agentPath) || !File.Exists(agentPath))
        {
            errorCode = 2; // File not found.
            return false;
        }

        if (!WTSQueryUserToken(unchecked((uint)sessionId), out var userToken))
        {
            errorCode = (uint)Marshal.GetLastWin32Error();
            return false;
        }

        IntPtr primaryToken = IntPtr.Zero;
        IntPtr environment = IntPtr.Zero;
        try
        {
            var desiredAccess = TOKEN_ASSIGN_PRIMARY | TOKEN_DUPLICATE | TOKEN_IMPERSONATE | TOKEN_QUERY;
            if (!DuplicateTokenEx(userToken, desiredAccess, IntPtr.Zero,
                    SecurityImpersonation, TokenPrimary, out primaryToken))
            {
                errorCode = (uint)Marshal.GetLastWin32Error();
                return false;
            }

            if (!CreateEnvironmentBlock(out environment, primaryToken, false))
            {
                errorCode = (uint)Marshal.GetLastWin32Error();
                return false;
            }

            var startupInfo = new STARTUPINFO
            {
                cb = Marshal.SizeOf<STARTUPINFO>(),
                lpDesktop = @"winsta0\default"
            };

            var commandLine = $"\"{agentPath}\" --session-agent";
            var created = CreateProcessAsUser(
                primaryToken,
                agentPath,
                commandLine,
                IntPtr.Zero,
                IntPtr.Zero,
                false,
                CreateUnicodeEnvironment,
                environment,
                Path.GetDirectoryName(agentPath) ?? AppContext.BaseDirectory,
                ref startupInfo,
                out var processInfo);

            if (created)
            {
                CloseHandle(processInfo.hProcess);
                CloseHandle(processInfo.hThread);
            }
            else
            {
                errorCode = (uint)Marshal.GetLastWin32Error();
            }

            return created;
        }
        finally
        {
            if (environment != IntPtr.Zero)
            {
                DestroyEnvironmentBlock(environment);
            }
            if (primaryToken != IntPtr.Zero)
            {
                CloseHandle(primaryToken);
            }
            CloseHandle(userToken);
        }
    }
}
