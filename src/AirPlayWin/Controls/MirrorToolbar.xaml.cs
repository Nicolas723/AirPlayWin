using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;

namespace AirPlayWin.Controls;

/// <summary>What the floating bar shows: whether recording is possible / on (and for how long), always on top, full screen.</summary>
public sealed record MirrorToolbarState(bool CanRecord, bool Recording, string RecordTime, bool Topmost, bool Fullscreen);

/// <summary>
/// Floating bar over the mirrored video (Review focus 1, airspace): a borderless window owned by MainWindow, because WPF
/// can't draw over the native video HWND. It doesn't take the activation when clicked (WS_EX_NOACTIVATE: the main window
/// keeps its shortcuts) and stays out of Alt+Tab; F6 in the main window gives it the keyboard on purpose. The owner
/// places, shows and hides it and runs the actions (its own handlers: nothing is duplicated here).
/// </summary>
public partial class MirrorToolbar : Window
{
    public event Action? ScreenshotRequested;
    public event Action? RecordRequested;
    public event Action? TopmostRequested;
    public event Action? FullscreenRequested;
    /// <summary>The keyboard goes back to the main window: Esc (true: hide the bar too) or F6 (false: it stays until idle).</summary>
    public event Action<bool>? LeaveRequested;
    /// <summary>A button was used: the idle count starts again.</summary>
    public event Action? Used;
    /// <summary>Ctrl+K with the keyboard in the bar: the owner leaves the bar and opens the palette.</summary>
    public event Action? PaletteRequested;

    /// <summary>Set by the owner when it closes for real. Until then a close (Alt+F4 with the keyboard in the bar, any
    /// WM_CLOSE) only hides the bar: the owner keeps one window and shows it again.</summary>
    public bool AllowClose { get; set; }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            // like Esc: hide and give the keyboard back to the window; after the close is over (no Hide while closing)
            Dispatcher.BeginInvoke(() => LeaveRequested?.Invoke(true));
            return;
        }
        base.OnClosing(e);
    }

    public MirrorToolbar() => InitializeComponent();

    /// <summary>The window handle, created if needed (so the bar can be placed before it is first shown).</summary>
    public IntPtr Handle => new WindowInteropHelper(this).EnsureHandle();

    /// <summary>The keyboard is in the bar (F6): it must not hide under the user.</summary>
    public bool HasKeyboard => IsActive && IsKeyboardFocusWithin;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        IntPtr h = new WindowInteropHelper(this).Handle;
        SetWindowLongPtr(h, GWL_EXSTYLE, (IntPtr)((long)GetWindowLongPtr(h, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
    }

    public void SetState(MirrorToolbarState s)
    {
        RecordButton.Visibility = s.CanRecord ? Visibility.Visible : Visibility.Collapsed;
        RecordButton.IsChecked = s.Recording;
        RecordDot.Visibility = RecordTime.Visibility = s.Recording ? Visibility.Visible : Visibility.Collapsed;
        RecordTime.Text = s.Recording ? "REC " + s.RecordTime : "";
        RecordButton.ToolTip = s.Recording ? "Detener grabación (Ctrl+R)" : "Grabar (Ctrl+R)";
        AutomationProperties.SetName(RecordButton, s.Recording ? $"Detener la grabación ({s.RecordTime})" : "Grabar la pantalla");

        TopmostButton.IsChecked = s.Topmost;
        TopmostIcon.Text = s.Topmost ? "\uE77A" : "\uE718";   // Unpin / Pin
        TopmostBadge.Visibility = s.Topmost ? Visibility.Visible : Visibility.Collapsed;
        TopmostButton.ToolTip = s.Topmost ? "Dejar de mantener encima" : "Mantener siempre encima";

        FullscreenButton.IsChecked = s.Fullscreen;
        FullscreenIcon.Text = s.Fullscreen ? "\uE73F" : "\uE740";   // BackToWindow / FullScreen
        FullscreenButton.ToolTip = s.Fullscreen ? "Salir de pantalla completa (Esc o F11)" : "Pantalla completa (F11)";
        AutomationProperties.SetName(FullscreenButton, s.Fullscreen ? "Salir de pantalla completa" : "Pantalla completa");
    }

    /// <summary>F6 from the main window: take the keyboard, on the first button.</summary>
    public void FocusFirst()
    {
        Activate();   // WS_EX_NOACTIVATE only stops a click from activating it
        Dispatcher.BeginInvoke(() => Keyboard.Focus(ScreenshotButton), System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>After full screen was toggled from the bar by keyboard: the owner's state change took the activation.</summary>
    public void FocusFullscreenButton()
    {
        Activate();
        Keyboard.Focus(FullscreenButton);
    }

    private void Screenshot_Click(object sender, RoutedEventArgs e) => Run(ScreenshotRequested);
    private void Record_Click(object sender, RoutedEventArgs e) => Run(RecordRequested);
    private void Topmost_Click(object sender, RoutedEventArgs e) => Run(TopmostRequested);
    private void Fullscreen_Click(object sender, RoutedEventArgs e) => Run(FullscreenRequested);

    private void Run(Action? action)
    {
        Used?.Invoke();
        action?.Invoke();   // the owner then calls SetState with the real state (a ToggleButton has already flipped itself)
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        switch (e.Key)
        {
            case Key.Escape: LeaveRequested?.Invoke(true); break;
            case Key.F6: LeaveRequested?.Invoke(false); break;
            // the window's shortcuts keep working while the bar has the keyboard
            case Key.F11: Run(FullscreenRequested); break;
            case Key.S when mods == ModifierKeys.Control: Run(ScreenshotRequested); break;
            case Key.R when mods == ModifierKeys.Control && RecordButton.IsVisible: Run(RecordRequested); break;
            case Key.K when mods == ModifierKeys.Control: PaletteRequested?.Invoke(); break;
            default:
                Used?.Invoke();   // Tab, arrows...: still in use
                return;
        }
        e.Handled = true;
    }

    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x00000080;
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int index, IntPtr value);
}
