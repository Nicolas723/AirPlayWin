using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;
using AirPlayWin.Services;
using Xunit;

namespace AirPlayWin.Tests;

public class GlobalHotkeysTests
{
    private const uint ModCtrl = 0x2, ModAlt = 0x1, ModShift = 0x4;
    private const uint VkF13 = 0x7C;   // unlikely to be taken by a real app

    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int exStyle, string cls, string? name, int style, int x, int y, int w, int h,
                                                IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);

    /// <summary>Runs the body on an STA thread with a hidden message window.</summary>
    private static void OnHiddenWindow(Action<IntPtr> body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            HwndSource? src = null;
            try
            {
                src = new HwndSource(new HwndSourceParameters("hotkey-test") { WindowStyle = 0, Width = 0, Height = 0 });
                body(src.Handle);
            }
            catch (Exception ex) { error = ex; }
            finally { src?.Dispose(); }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error is not null) throw new Exception("test body failed", error);
    }

    [Fact]
    public void Registering_the_same_hotkey_twice_returns_false_without_throwing()
        => OnHiddenWindow(hwnd =>
        {
            using var keys = new GlobalHotkeys();
            Assert.True(keys.Register(hwnd, 1, ModCtrl | ModAlt | ModShift, VkF13));
            bool second = true;
            var ex = Record.Exception(() => { second = keys.Register(hwnd, 2, ModCtrl | ModAlt | ModShift, VkF13); });
            Assert.Null(ex);
            Assert.False(second);
        });

    [Fact]
    public void Pressed_is_raised_with_the_id_of_the_hotkey()
        => OnHiddenWindow(hwnd =>
        {
            using var keys = new GlobalHotkeys();
            Assert.True(keys.Register(hwnd, 7, ModCtrl | ModAlt | ModShift, VkF13));
            int got = -1;
            keys.Pressed += id => got = id;
            SendMessage(hwnd, 0x0312 /* WM_HOTKEY */, (IntPtr)7, IntPtr.Zero);
            Assert.Equal(7, got);
        });

    [Fact]
    public void Dispose_frees_the_hotkey_so_it_can_be_registered_again()
        => OnHiddenWindow(hwnd =>
        {
            var first = new GlobalHotkeys();
            Assert.True(first.Register(hwnd, 1, ModCtrl | ModAlt | ModShift, VkF13));
            first.Dispose();
            using var second = new GlobalHotkeys();
            Assert.True(second.Register(hwnd, 1, ModCtrl | ModAlt | ModShift, VkF13));
        });

    [Fact]
    public void A_window_without_HwndSource_is_refused_and_the_hotkey_is_left_free()
        => OnHiddenWindow(hwnd =>
        {
            // a plain Win32 window: RegisterHotKey works on it, but WPF can never deliver its WM_HOTKEY
            IntPtr bare = CreateWindowEx(0, "STATIC", null, 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            Assert.NotEqual(IntPtr.Zero, bare);
            try
            {
                using var keys = new GlobalHotkeys();
                Assert.False(keys.Register(bare, 1, ModCtrl | ModAlt | ModShift, VkF13));
                using var other = new GlobalHotkeys();
                Assert.True(other.Register(hwnd, 1, ModCtrl | ModAlt | ModShift, VkF13));   // not left registered on the bare window
            }
            finally { DestroyWindow(bare); }
        });
}
