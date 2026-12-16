using System.Runtime.InteropServices;

namespace MiniRing.Studio;

internal static class DemoWindow
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    public static bool Place()
    {
        if (!OperatingSystem.IsWindows()) { return false; }
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var window = process.MainWindowHandle;
        return window != 0 && SetWindowPos(window, new nint(-1), 40, 10, 1330, 780, 0x40) && SetForegroundWindow(window);
    }
}

