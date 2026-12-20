using System.Runtime.InteropServices;

namespace MiniRing.Studio;

internal static class DemoWindow
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(uint action, uint param, ref Rect rect, uint flags);

    private struct Rect { public int Left, Top, Right, Bottom; }

    /// <summary>モニターの左半分（作業領域の幅の半分・高さいっぱいの縦長）へ置く。右半分は AI エージェントの窓の想定。</summary>
    public static bool PlaceLeftHalf()
    {
        if (!OperatingSystem.IsWindows()) { return false; }
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var window = process.MainWindowHandle;
        var area = default(Rect);
        if (window == 0 || !SystemParametersInfo(0x30, 0, ref area, 0)) { return false; } // SPI_GETWORKAREA（主モニタ）
        return SetWindowPos(window, 0, area.Left, area.Top, (area.Right - area.Left) / 2, area.Bottom - area.Top, 0x44); // NOZORDER | SHOWWINDOW
    }

    public static bool Place()
    {
        if (!OperatingSystem.IsWindows()) { return false; }
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var window = process.MainWindowHandle;
        return window != 0 && SetWindowPos(window, new nint(-1), 40, 10, 1330, 780, 0x40) && SetForegroundWindow(window);
    }
}

