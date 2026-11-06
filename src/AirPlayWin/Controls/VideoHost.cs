using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace AirPlayWin.Controls;

/// <summary>
/// Hosts a plain Win32 child window inside WPF. Its HWND is handed to the native
/// receiver so GStreamer's d3d11videosink renders the mirrored screen into it.
/// (WPF content cannot be drawn on top of it: "airspace" rule.)
/// </summary>
public sealed class VideoHost : HwndHost
{
    private const int WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_CLIPCHILDREN = 0x02000000, WS_CLIPSIBLINGS = 0x04000000;
    private const int SS_BLACKRECT = 0x00000004;

    public IntPtr VideoHandle { get; private set; }

    /// <summary>Raised when the user double-clicks the video (Win32 messages bypass WPF input).</summary>
    public event Action? DoubleClicked;

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        VideoHandle = CreateWindowEx(0, "STATIC", "", WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN | WS_CLIPSIBLINGS | SS_BLACKRECT,
                                     0, 0, 1, 1, hwndParent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (VideoHandle == IntPtr.Zero)
            throw new InvalidOperationException("CreateWindowEx failed: " + Marshal.GetLastWin32Error());
        return new HandleRef(this, VideoHandle);
    }

    protected override void DestroyWindowCore(HandleRef hwnd) => DestroyWindow(hwnd.Handle);

    protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_LBUTTONDBLCLK = 0x0203;
        if (msg == WM_LBUTTONDBLCLK) DoubleClicked?.Invoke();
        return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int exStyle, string className, string windowName, int style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);
}
