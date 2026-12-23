using System.Text;

namespace NetPulseMonitor.Core;

public static class FullscreenDetector
{
    private static readonly HashSet<string> ShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Windows.UI.Core.CoreWindow",
        "NotifyIconOverflowWindow"
    };

    public static bool IsFullscreenAppActive(IntPtr ownOverlayHandle, IntPtr ownDashboardHandle)
    {
        try
        {
            // 1. Official Windows notification state API catches D3D games & presentation mode
            int hr = NativeMethods.SHQueryUserNotificationState(out var state);
            if (hr == 0)
            {
                if (state == NativeMethods.QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN ||
                    state == NativeMethods.QUERY_USER_NOTIFICATION_STATE.QUNS_PRESENTATION_MODE)
                {
                    return true;
                }
            }

            // 2. Fallback window-bounds check for borderless fullscreen video/browser apps
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == ownOverlayHandle || fg == ownDashboardHandle)
                return false;

            var className = new StringBuilder(64);
            NativeMethods.GetClassName(fg, className, className.Capacity);
            if (ShellClasses.Contains(className.ToString()))
                return false;

            if (!NativeMethods.GetWindowRect(fg, out var rect))
                return false;

            var screen = Screen.FromHandle(fg).Bounds;
            return rect.Left <= screen.Left &&
                   rect.Top <= screen.Top &&
                   rect.Right >= screen.Right &&
                   rect.Bottom >= screen.Bottom;
        }
        catch
        {
            return false;
        }
    }
}
