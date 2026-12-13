using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace AirPlayWin.Services;

/// <summary>
/// System-wide hotkeys (RegisterHotKey) delivered as WM_HOTKEY through the window's HwndSource. A hotkey that another
/// app already owns is not an error: Register returns false, logs it, and the app goes on without it.
/// </summary>
public sealed class GlobalHotkeys : IDisposable
{
    public const uint ModAlt = 0x1, ModControl = 0x2, ModShift = 0x4, ModWin = 0x8, ModNoRepeat = 0x4000;
    private const int WmHotkey = 0x0312;

    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly List<(IntPtr Hwnd, int Id)> _registered = new();
    private HwndSource? _source;
    private bool _disposed;

    /// <summary>A registered hotkey was pressed (its id).</summary>
    public event Action<int>? Pressed;

    /// <summary>Registers the hotkey for the window. False (never an exception) when it is taken or the call fails.</summary>
    public bool Register(IntPtr hwnd, int id, uint modifiers, uint vk)
    {
        if (_disposed || hwnd == IntPtr.Zero) return false;
        try
        {
            if (!RegisterHotKey(hwnd, id, modifiers, vk))
            {
                int error = Marshal.GetLastWin32Error();   // read before anything else can overwrite it
                AppLog.Write($"global hotkey {id} not registered (probably in use by another app): error {error}");
                return false;
            }
            if (_source is null)
            {
                // WM_HOTKEY only reaches us through the window's HwndSource: without it the hotkey would never be delivered
                _source = HwndSource.FromHwnd(hwnd);
                if (_source is null)
                {
                    UnregisterHotKey(hwnd, id);
                    AppLog.Write($"global hotkey {id} not registered: the window has no HwndSource");
                    return false;
                }
                _source.AddHook(WndProc);
            }
            _registered.Add((hwnd, id));
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"global hotkey {id} failed: {ex.Message}");
            return false;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey)
        {
            int id = wParam.ToInt32();
            if (_registered.Exists(r => r.Id == id))
            {
                handled = true;
                try { Pressed?.Invoke(id); }
                catch (Exception ex) { AppLog.Write($"global hotkey {id} handler failed: {ex.Message}"); }
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var (hwnd, id) in _registered)
            try { UnregisterHotKey(hwnd, id); } catch { }
        _registered.Clear();
        _source?.RemoveHook(WndProc);
        _source = null;
    }
}
