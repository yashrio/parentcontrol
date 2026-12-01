using System.Runtime.InteropServices;

namespace SysMonitorPct;

/// <summary>
/// A hidden top-level window that participates in cancellable Windows shutdown negotiation.
/// </summary>
internal sealed class ShutdownGuardWindow : NativeWindow
{
    private const int WM_QUERYENDSESSION = 0x0011;
    private const int WM_ENDSESSION = 0x0016;
    private const int WM_QUIT = 0x0012;

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ShutdownBlockReasonCreate(IntPtr hwnd, string reason);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ShutdownBlockReasonDestroy(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    public void Run()
    {
        CreateHandle(new CreateParams
        {
            Caption = "ParentControl Session Guard",
            Style = 0x00CF0000 // WS_OVERLAPPEDWINDOW, but WS_VISIBLE is not set.
        });

        Application.Run();
    }

    public void Stop()
    {
        if (Handle != IntPtr.Zero)
        {
            PostMessage(Handle, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        }
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_QUERYENDSESSION:
                // Returning zero vetoes a normal shutdown. Forced shutdown still proceeds.
                ShutdownBlockReasonCreate(Handle, "ParentControl 正在保护本机");
                m.Result = IntPtr.Zero;
                return;
            case WM_ENDSESSION:
                if (m.WParam == IntPtr.Zero)
                {
                    ShutdownBlockReasonDestroy(Handle);
                }
                break;
        }

        base.WndProc(ref m);
    }
}
