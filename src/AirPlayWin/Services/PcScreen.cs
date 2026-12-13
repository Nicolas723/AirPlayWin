using System.Runtime.InteropServices;

namespace AirPlayWin.Services;

public sealed record PcMonitor(int Index, string Name, int X, int Y, int Width, int Height, bool Primary);

/// <summary>
/// Screenshots of the PC's monitors for the web app. GDI capture runs on a thread switched to
/// per-monitor DPI awareness (the app itself is only system-aware, which would virtualize the
/// coordinates of monitors with a different scale); encoding uses WinRT imaging (thread-agnostic).
/// </summary>
public static class PcScreen
{
    public static List<PcMonitor> ListMonitors() => OnDpiAwareThread(EnumMonitors);

    /// <summary>JPEG of monitor <paramref name="index"/> (see <see cref="ListMonitors"/>), scaled to at most <paramref name="maxWidth"/> px wide.</summary>
    public static Task<byte[]> CaptureJpegAsync(int index, int maxWidth = 1920, double quality = 0.82) =>
        // capture + encode on the DPI-aware thread. WPF/WIC encoding is used because the WinRT
        // BitmapEncoder path leaked ~2 MB of native memory per frame (≈2 GB after a minute of live view)
        Task.FromResult(OnDpiAwareThread(() =>
        {
            var monitors = EnumMonitors();
            var m = monitors.FirstOrDefault(x => x.Index == index) ?? monitors.FirstOrDefault(x => x.Primary)
                    ?? throw new InvalidOperationException("no monitor");
            byte[] pixels = Grab(m.X, m.Y, m.Width, m.Height);
            System.Windows.Media.Imaging.BitmapSource src = System.Windows.Media.Imaging.BitmapSource.Create(
                m.Width, m.Height, 96, 96, System.Windows.Media.PixelFormats.Bgr32, null, pixels, m.Width * 4);
            if (m.Width > maxWidth)
            {
                double k = (double)maxWidth / m.Width;
                src = new System.Windows.Media.Imaging.TransformedBitmap(src, new System.Windows.Media.ScaleTransform(k, k));
            }
            var enc = new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = (int)Math.Round(Math.Clamp(quality, 0.2, 1.0) * 100) };
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(src));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        }));

    /// <summary>Lossless PNG of monitor <paramref name="index"/> at full resolution (no scaling).</summary>
    public static byte[] CapturePng(int index) =>
        OnDpiAwareThread(() =>
        {
            var monitors = EnumMonitors();
            var m = monitors.FirstOrDefault(x => x.Index == index) ?? monitors.FirstOrDefault(x => x.Primary)
                    ?? throw new InvalidOperationException("no monitor");
            byte[] pixels = Grab(m.X, m.Y, m.Width, m.Height);
            var src = System.Windows.Media.Imaging.BitmapSource.Create(
                m.Width, m.Height, 96, 96, System.Windows.Media.PixelFormats.Bgr32, null, pixels, m.Width * 4);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(src));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        });

    /// <summary>Union of all monitors in physical pixels (what SendInput's absolute coordinates map onto).</summary>
    public static (int X, int Y, int Width, int Height) VirtualDesktop(IReadOnlyList<PcMonitor> monitors)
    {
        int l = monitors.Min(m => m.X), t = monitors.Min(m => m.Y);
        int r = monitors.Max(m => m.X + m.Width), b = monitors.Max(m => m.Y + m.Height);
        return (l, t, r - l, b - t);
    }

    // ---------- capture ----------

    private static byte[] Grab(int x, int y, int w, int h)
    {
        IntPtr screen = GetDC(IntPtr.Zero), mem = IntPtr.Zero, bmp = IntPtr.Zero, old = IntPtr.Zero;
        try
        {
            mem = CreateCompatibleDC(screen);
            bmp = CreateCompatibleBitmap(screen, w, h);
            old = SelectObject(mem, bmp);
            if (!BitBlt(mem, 0, 0, w, h, screen, x, y, SRCCOPY | CAPTUREBLT))
                throw new InvalidOperationException("BitBlt failed (locked screen or secure desktop?)");
            SelectObject(mem, old);
            old = IntPtr.Zero;
            var bi = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<BITMAPINFOHEADER>(), biWidth = w, biHeight = -h,   // negative = top-down rows
                biPlanes = 1, biBitCount = 32, biCompression = 0,
            };
            var pixels = new byte[w * h * 4];
            if (GetDIBits(mem, bmp, 0, (uint)h, pixels, ref bi, 0) == 0) throw new InvalidOperationException("GetDIBits failed");
            return pixels;
        }
        finally
        {
            if (old != IntPtr.Zero) SelectObject(mem, old);
            if (bmp != IntPtr.Zero) DeleteObject(bmp);
            if (mem != IntPtr.Zero) DeleteDC(mem);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    private static List<PcMonitor> EnumMonitors()
    {
        var list = new List<PcMonitor>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (hMon, _, _, _) =>
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(hMon, ref info))
            {
                var r = info.rcMonitor;
                list.Add(new PcMonitor(0, info.szDevice.TrimStart('\\', '.'), r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, (info.dwFlags & 1) != 0));
            }
            return true;
        }, IntPtr.Zero);
        // stable, left-to-right order like Windows' display settings
        return list.OrderBy(m => m.X).ThenBy(m => m.Y).Select((m, i) => m with { Index = i, Name = $"Pantalla {i + 1}" }).ToList();
    }

    /// <summary>Runs <paramref name="work"/> on a short-lived thread with per-monitor-v2 DPI awareness.</summary>
    private static T OnDpiAwareThread<T>(Func<T> work)
    {
        T result = default!;
        Exception? error = null;
        var t = new Thread(() =>
        {
            var prev = SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
            try { result = work(); }
            catch (Exception ex) { error = ex; }
            finally { if (prev != IntPtr.Zero) SetThreadDpiAwarenessContext(prev); }
        }) { IsBackground = true, Name = "AirPlayWin screen capture" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error is not null) throw error;
        return result;
    }

    // ---------- interop ----------

    private const int SRCCOPY = 0x00CC0020, CAPTUREBLT = 0x40000000;
    private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new(-4);

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor, rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr rect, IntPtr data);

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);
    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int w, int h);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr hdc, IntPtr bmp, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER bi, uint usage);
}
