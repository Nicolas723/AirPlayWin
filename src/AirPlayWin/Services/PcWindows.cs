using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace AirPlayWin.Services;

public sealed record PcWindow(long Handle, string Title, string App, bool Minimized, bool Foreground);

/// <summary>Top-level windows the user can switch to (like Alt+Tab), and actions on them.</summary>
public static class PcWindows
{
    public static List<PcWindow> List()
    {
        var result = new List<PcWindow>();
        IntPtr fg = GetForegroundWindow();
        var names = new Dictionary<uint, string>();
        EnumWindows((h, _) =>
        {
            if (!IsAltTabWindow(h)) return true;
            int len = GetWindowTextLength(h);
            if (len == 0) return true;
            var sb = new StringBuilder(len + 1);
            GetWindowText(h, sb, sb.Capacity);
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == Environment.ProcessId && sb.ToString().Length == 0) return true;
            if (!names.TryGetValue(pid, out var app))
            {
                app = ProcessLabel(pid);
                names[pid] = app;
            }
            result.Add(new PcWindow(h.ToInt64(), sb.ToString(), app, IsIconic(h), h == fg));
            return true;
        }, IntPtr.Zero);
        return result;
    }

    /// <summary>"focus", "minimize", "maximize", "restore" or "close". False if the window is gone.</summary>
    public static bool Act(long handle, string action)
    {
        var h = new IntPtr(handle);
        if (!IsWindow(h) || !IsAltTabWindow(h)) return false;
        switch (action)
        {
            case "focus":
                if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
                // Windows only lets the foreground process change the foreground window; a synthetic Alt
                // keystroke counts as user input and lifts that restriction for this call
                PcInput.TapAlt();
                SetForegroundWindow(h);
                break;
            case "minimize": ShowWindow(h, SW_MINIMIZE); break;
            case "maximize": ShowWindow(h, SW_MAXIMIZE); break;
            case "restore": ShowWindow(h, SW_RESTORE); break;
            case "close": PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); break;
            default: return false;
        }
        return true;
    }

    /// <summary>Same filter as the Alt+Tab list: visible, unowned (or app-window), not a tool window, not cloaked.</summary>
    private static bool IsAltTabWindow(IntPtr h)
    {
        if (!IsWindowVisible(h)) return false;
        long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
        if ((ex & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0) return false;   // NOACTIVATE: docks, bars, overlays
        var cls = new StringBuilder(64);
        GetClassName(h, cls, cls.Capacity);
        if (cls.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        if (GetWindow(h, GW_OWNER) != IntPtr.Zero && (ex & WS_EX_APPWINDOW) == 0) return false;
        if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return false;   // other virtual desktop / UWP host
        return true;
    }

    internal static string ProcessLabel(uint pid)
    {
        try
        {
            using var p = Process.GetProcessById((int)pid);
            string name = "";
            try { name = p.MainModule?.FileVersionInfo.FileDescription ?? ""; } catch (Exception) { }
            return string.IsNullOrWhiteSpace(name) ? p.ProcessName : name.Trim();
        }
        catch (Exception) { return "App"; }
    }

    // ---------- interop ----------

    private const int GWL_EXSTYLE = -20, SW_MINIMIZE = 6, SW_MAXIMIZE = 3, SW_RESTORE = 9, DWMWA_CLOAKED = 14;
    private const long WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x08000000;
    private const uint GW_OWNER = 4, WM_CLOSE = 0x0010;

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder name, int max);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
}
