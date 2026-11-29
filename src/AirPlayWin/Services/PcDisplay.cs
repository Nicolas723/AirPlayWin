using System.Runtime.InteropServices;

namespace AirPlayWin.Services;

/// <summary>Brightness of a monitor (DDC/CI). <see cref="Brightness"/> is null when the monitor doesn't support it.</summary>
public sealed record MonitorBrightness(int Index, string Name, int? Brightness);

/// <summary>
/// Monitor brightness over DDC/CI (most external monitors; laptop panels are not covered) and a warm
/// "night" filter applied through each display's gamma ramp (independent of Windows Night Light, which
/// has no public API). The filter is reset when AirPlayWin closes.
/// </summary>
public static class PcDisplay
{
    private static readonly object _gate = new();
    public static int Warmth { get; private set; }   // 0..100

    public static List<MonitorBrightness> List()
    {
        lock (_gate)
        {
            var result = new List<MonitorBrightness>();
            foreach (var (m, index) in Monitors())
            {
                int? value = null;
                WithPhysical(m.Handle, pm =>
                {
                    if (GetMonitorBrightness(pm, out uint min, out uint cur, out uint max) && max > min)
                        value = (int)Math.Round((cur - min) * 100.0 / (max - min));
                });
                result.Add(new MonitorBrightness(index, $"Pantalla {index + 1}", value));
            }
            return result;
        }
    }

    public static bool SetBrightness(int index, int percent)
    {
        lock (_gate)
        {
            var target = Monitors().FirstOrDefault(x => x.Index == index);
            if (target.Mon.Handle == IntPtr.Zero) return false;
            bool ok = false;
            WithPhysical(target.Mon.Handle, pm =>
            {
                if (GetMonitorBrightness(pm, out uint min, out _, out uint max) && max > min)
                    ok |= SetMonitorBrightness(pm, (uint)(min + Math.Clamp(percent, 0, 100) * (max - min) / 100.0));
            });
            return ok;
        }
    }

    /// <summary>Warm filter, 0 (off) .. 100. Returns false if the graphics driver refuses gamma changes.</summary>
    public static bool SetWarmth(int percent)
    {
        lock (_gate)
        {
            percent = Math.Clamp(percent, 0, 100);
            double w = percent / 100.0;
            // Windows rejects ramps that stray too far from identity, so stay within a moderate range
            double g = 1 - 0.18 * w, b = 1 - 0.42 * w;
            var ramp = new ushort[3 * 256];
            for (int i = 0; i < 256; i++)
            {
                int v = i * 257;
                ramp[i] = (ushort)v;
                ramp[256 + i] = (ushort)Math.Min(65535, v * g);
                ramp[512 + i] = (ushort)Math.Min(65535, v * b);
            }
            bool any = false;
            foreach (var (m, _) in Monitors())
            {
                IntPtr dc = CreateDC("DISPLAY", m.Device, null, IntPtr.Zero);
                if (dc == IntPtr.Zero) continue;
                try { any |= SetDeviceGammaRamp(dc, ramp); }
                finally { DeleteDC(dc); }
            }
            if (any) Warmth = percent;
            return any;
        }
    }

    // ---------- helpers ----------

    private readonly record struct Mon(IntPtr Handle, string Device, int X, int Y);

    /// <summary>Monitors in the same left-to-right order (and names) as PcScreen.</summary>
    private static List<(Mon Mon, int Index)> Monitors()
    {
        var list = new List<Mon>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (h, _, _, _) =>
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(h, ref info)) list.Add(new Mon(h, info.szDevice, info.rcMonitor.Left, info.rcMonitor.Top));
            return true;
        }, IntPtr.Zero);
        return list.OrderBy(m => m.X).ThenBy(m => m.Y).Select((m, i) => (m, i)).ToList();
    }

    private static void WithPhysical(IntPtr hMonitor, Action<IntPtr> action)
    {
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out uint n) || n == 0) return;
        var arr = new PHYSICAL_MONITOR[n];
        if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, n, arr)) return;
        try { foreach (var pm in arr) action(pm.hPhysicalMonitor); }
        finally { DestroyPhysicalMonitors(n, arr); }
    }

    // ---------- interop ----------

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor, rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr rect, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);
    [DllImport("dxva2.dll")] private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);
    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count, [Out] PHYSICAL_MONITOR[] monitors);
    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] private static extern bool DestroyPhysicalMonitors(uint count, PHYSICAL_MONITOR[] monitors);
    [DllImport("dxva2.dll")] private static extern bool GetMonitorBrightness(IntPtr monitor, out uint min, out uint current, out uint max);
    [DllImport("dxva2.dll")] private static extern bool SetMonitorBrightness(IntPtr monitor, uint value);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateDC(string driver, string device, string? output, IntPtr init);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool SetDeviceGammaRamp(IntPtr dc, ushort[] ramp);
}
