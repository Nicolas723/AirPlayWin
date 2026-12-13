using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AirPlayWin.Commands;

namespace AirPlayWin.Controls;

/// <summary>
/// Ctrl+K palette: search box + results from the PC command catalog. ↑/↓ choose, Enter runs, Esc closes; each row has a
/// "Fijar en la barra" / "Quitar de la barra" button (Tab reaches them). The host runs commands and stores the bar.
/// </summary>
public partial class CommandPalette : UserControl
{
    /// <summary>Runs a command by id; the palette is already closed when it's called.</summary>
    public Func<string, Task>? Execute { get; set; }
    /// <summary>Ids now on the quick bar.</summary>
    public Func<IReadOnlyCollection<string>>? Pinned { get; set; }
    /// <summary>Pins or unpins an id; returns null when done, or a message saying why not.</summary>
    public Func<string, string?>? TogglePin { get; set; }

    private readonly ObservableCollection<Row> _rows = new();
    private IInputElement? _focusBefore;

    public CommandPalette()
    {
        InitializeComponent();
        List.ItemsSource = _rows;
    }

    public bool IsOpen => Pop.IsOpen;

    /// <summary>Opens the palette over <paramref name="over"/> (the window content), with an empty search.
    /// <paramref name="top"/>: where the card starts (e.g. under the quick bar, so pinning shows there live).</summary>
    public void Open(FrameworkElement over, double top = double.NaN)
    {
        if (Pop.IsOpen) return;
        _focusBefore = Keyboard.FocusedElement;
        double w = over.ActualWidth, h = over.ActualHeight;
        Pop.PlacementTarget = over;
        Pop.HorizontalOffset = Pop.VerticalOffset = 0;
        ScrimLayer.Width = w;
        ScrimLayer.Height = h;
        if (double.IsNaN(top) || top > h - 300) top = h < 560 ? 16 : 64;
        Card.Margin = new Thickness(12, top, 12, 12);
        Card.Width = Math.Min(580, Math.Max(260, w - 24));
        List.MaxHeight = Math.Max(140, Math.Min(440, h - top - 12 - 58 - 46 - 16));   // search row, footer, padding
        Message.Text = "";
        SearchBox.Text = "";
        Fill("");
        Pop.IsOpen = true;
        Dispatcher.BeginInvoke(() => Keyboard.Focus(SearchBox), DispatcherPriority.Input);
    }

    public void Close() => Pop.IsOpen = false;

    private void Pop_Closed(object? sender, EventArgs e)
    {
        if (_focusBefore is UIElement { IsVisible: true, Focusable: true } el) el.Focus();
        else Window.GetWindow(this)?.Focus();   // it went away (bar collapsed): the window keeps the shortcuts working
        _focusBefore = null;
    }

    private void Fill(string query)
    {
        var pinned = Pinned?.Invoke() ?? Array.Empty<string>();
        IReadOnlyList<PcCommand> found = string.IsNullOrWhiteSpace(query) ? PcCommandCatalog.All : CommandSearch.Find(PcCommandCatalog.All, query);
        _rows.Clear();
        foreach (var c in found) _rows.Add(new Row(c, pinned.Contains(c.Id)));
        Placeholder.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoResults.Text = $"Nada coincide con «{query.Trim()}». Prueba con otra palabra, como «mute» o «captura».";
        NoResults.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        List.Visibility = _rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        Select(_rows.Count > 0 ? 0 : -1);
    }

    private void Select(int index)
    {
        List.SelectedIndex = index;
        if (index >= 0) List.ScrollIntoView(_rows[index]);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        Message.Text = "";
        Fill(SearchBox.Text);
    }

    private void Root_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                Close();
                e.Handled = true;
                break;
            case Key.Down or Key.Up when _rows.Count > 0:
                int i = List.SelectedIndex + (e.Key == Key.Down ? 1 : -1);
                Select((i + _rows.Count) % _rows.Count);
                e.Handled = true;
                break;
            case Key.Enter when Keyboard.FocusedElement is not Button:   // on a pin button, Enter presses it
                if (List.SelectedItem is Row row) Run(row);
                e.Handled = true;
                break;
        }
    }

    private void Row_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is Row row) Run(row);
    }

    private async void Run(Row row)
    {
        Close();
        if (Execute is null) return;
        try { await Execute(row.Id); }
        catch (Exception ex) { AppLog.Write($"palette '{row.Id}' failed: {ex.Message}"); }
    }

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Row row || TogglePin is null) return;
        Message.Text = TogglePin(row.Id) ?? "";
        var pinned = Pinned?.Invoke() ?? Array.Empty<string>();
        foreach (var r in _rows) r.Pinned = pinned.Contains(r.Id);
    }

    private void Scrim_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource == ScrimLayer) Close();
    }

    // clicks on empty parts of the card don't reach the scrim
    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    /// <summary>One result row; Pinned changes in place so the focused pin button survives a toggle.</summary>
    public sealed class Row(PcCommand command, bool pinned) : INotifyPropertyChanged
    {
        public string Id => command.Id;
        public string Title => command.Title;
        public string Subtitle => command.Subtitle;
        public string Glyph => command.Glyph;

        private bool _pinned = pinned;
        public bool Pinned
        {
            get => _pinned;
            set
            {
                if (_pinned == value) return;
                _pinned = value;
                foreach (var p in new[] { nameof(Pinned), nameof(PinText), nameof(PinGlyph), nameof(PinName) })
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
            }
        }
        public string PinText => Pinned ? "Quitar" : "Fijar";
        public string PinGlyph => Pinned ? "" : "";   // Unpin / Pin
        public string PinName => Pinned ? $"Quitar {Title} de la barra" : $"Fijar {Title} en la barra";

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
