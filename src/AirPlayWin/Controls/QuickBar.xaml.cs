using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AirPlayWin.Commands;
using AirPlayWin.Services;

namespace AirPlayWin.Controls;

/// <summary>
/// Configurable bar of PC quick actions: each button shows glyph + name + state. The state is read every 2 s while the
/// bar is visible and right after each action. The host runs the commands (Execute) and says what only the window
/// knows (WindowInfo: mirroring, recording...).
/// </summary>
public partial class QuickBar : UserControl
{
    /// <summary>Runs a command by id (MainWindow.RunCommandAsync).</summary>
    public Func<string, Task>? Execute { get; set; }
    /// <summary>Window-side state used by record / fullscreen / topmost / screenshot.</summary>
    public Func<PcWindowState>? WindowInfo { get; set; }
    /// <summary>The dashed "pin more" button: the host opens the palette.</summary>
    public event Action? AddRequested;

    private readonly ObservableCollection<Item> _items = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private QuickSnapshot? _snap;
    private bool _reading;
    private bool _dirty;   // a refresh was asked while a read was in flight: read again when it ends

    /// <summary>Icon-only buttons: on while the full ones don't fit the width the bar gets.</summary>
    public static readonly DependencyProperty CompactProperty =
        DependencyProperty.Register(nameof(Compact), typeof(bool), typeof(QuickBar), new PropertyMetadata(false));
    public bool Compact
    {
        get => (bool)GetValue(CompactProperty);
        private set => SetValue(CompactProperty, value);
    }

    private double _fullWidth;   // width the full buttons need (measured the last time they were shown)

    public QuickBar()
    {
        InitializeComponent();
        Items.ItemsSource = _items;
        Scroller.SizeChanged += (_, _) => FitWidth();
        Strip.SizeChanged += (_, _) => FitWidth();
        _timer.Tick += (_, _) => Refresh();
        IsVisibleChanged += (_, _) =>
        {
            // no polling while hidden (tray, mirroring, full screen)
            if (IsVisible) { _timer.Start(); Refresh(); }
            else _timer.Stop();
        };
    }

    public IReadOnlyList<string> Ids => _items.Select(i => i.Id).ToList();

    /// <summary>Shows these commands, in order (unknown ids are skipped).</summary>
    public void SetIds(IEnumerable<string> ids)
    {
        var wanted = ids.Select(id => PcCommandCatalog.All.FirstOrDefault(c => c.Id == id)).OfType<PcCommand>().ToList();
        if (wanted.Select(c => c.Id).SequenceEqual(_items.Select(i => i.Id))) return;
        _items.Clear();
        foreach (var c in wanted) _items.Add(new Item(c));
        Compact = false;   // measure the new set at full size; FitWidth compacts it again if needed
        Render();
    }

    /// <summary>Full buttons when they fit, icon-only when not (with hysteresis: the full width is remembered).</summary>
    private void FitWidth()
    {
        double available = Scroller.ActualWidth;
        if (available <= 0) return;
        if (!Compact)
        {
            _fullWidth = Strip.ActualWidth;
            if (_fullWidth > available + 0.5) Compact = true;
        }
        else if (_fullWidth <= available)
        {
            Compact = false;
        }
        UpdateMoreHint();
    }

    private void Scroller_ScrollChanged(object sender, ScrollChangedEventArgs e) => UpdateMoreHint();

    /// <summary>The fade + chevron at the right edge while some buttons are scrolled out of sight.</summary>
    private void UpdateMoreHint() =>
        MoreHint.Visibility = Scroller.ScrollableWidth > 0.5 && Scroller.HorizontalOffset < Scroller.ScrollableWidth - 0.5
            ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Reads the PC state off the UI thread and redraws. Safe to call often: a call during a read does not
    /// start a second one, it makes the running read repeat once so an action's new state is never missed.</summary>
    public async void Refresh()
    {
        Render();   // window-side state (recording, full screen...) needs no read
        if (_reading) { _dirty = true; return; }
        _reading = true;
        try
        {
            do
            {
                _dirty = false;
                try { _snap = await Task.Run(QuickState.Snapshot); }
                catch (Exception ex) { AppLog.Write("quick bar state: " + ex.Message); }
                Render();
            } while (_dirty);
        }
        finally { _reading = false; }
    }

    private void Render()
    {
        var snap = _snap ?? new QuickSnapshot(false, true, false, false, ClipAvailability.Ready);
        var win = WindowInfo?.Invoke() ?? new PcWindowState(false, false, false, false);
        foreach (var item in _items.Where(i => !i.Busy))
        {
            var s = QuickItemStates.Describe(item.Id, snap, win);
            item.Update(_snap is null ? "…" : s.Text, s.Glyph, _snap is null ? QuickTone.Normal : s.Tone);
        }
    }

    private async void Item_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Item item || Execute is null || item.Busy) return;
        // "processing" (a screenshot takes a moment) and no double runs; the button stays enabled so it keeps the focus
        item.Busy = true;
        item.Update("Un momento…", item.Glyph, QuickTone.Normal);
        try { await Execute(item.Id); }
        catch (Exception ex) { AppLog.Write($"quick bar '{item.Id}' failed: {ex.Message}"); }
        finally { item.Busy = false; }
        Render();   // the host already asked for a refresh after the command; this only frees the busy button
    }

    private void AddButton_Click(object sender, RoutedEventArgs e) => AddRequested?.Invoke();

    private void Scroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Scroller.ScrollableWidth <= 0) return;
        Scroller.ScrollToHorizontalOffset(Scroller.HorizontalOffset - e.Delta / 2.0);
        e.Handled = true;
    }

    /// <summary>One button. Mutable so a refresh doesn't rebuild the buttons (and lose the keyboard focus).</summary>
    public sealed class Item(PcCommand command) : INotifyPropertyChanged
    {
        public string Id => command.Id;
        public string Title => command.Title;
        public string Glyph { get; private set; } = command.Glyph;
        public string Text { get; private set; } = "";
        public QuickTone Tone { get; private set; }
        public string AccessibleName => $"{command.Title}: {Text}";
        public string ToolTip => $"{command.Title}: {Text} · {command.Subtitle}";

        public bool Busy { get; set; }

        public void Update(string text, string glyph, QuickTone tone)
        {
            if (text == Text && glyph == Glyph && tone == Tone) return;
            Text = text; Glyph = glyph; Tone = tone;
            Changed(nameof(Text)); Changed(nameof(Glyph)); Changed(nameof(Tone));
            Changed(nameof(AccessibleName)); Changed(nameof(ToolTip));
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
