using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using AirPlayWin.FileShare;
using AirPlayWin.Native;

namespace AirPlayWin;

public partial class MainWindow : Window
{
    private readonly AirPlayReceiver _receiver;
    private readonly AppSettings _settings;

    // track progress: last reported position, extrapolated locally while playing
    private readonly System.Windows.Threading.DispatcherTimer _progressTimer;
    private double _trackPos, _trackDur;
    private DateTime _trackPosAt;
    private bool _trackPlaying;
    private DateTime _lastActivity;   // last audio-packet heartbeat
    private DateTime _lastPacketPos;  // last time the position came from the audio stream itself
    private static readonly TimeSpan PauseAfterSilence = TimeSpan.FromMilliseconds(800);

    private DacpRemote? _remote;

    // ---------- activity log ----------
    public sealed record ActivityItem(string Time, string Glyph, Brush GlyphBrush, string Title, string Detail);
    private readonly System.Collections.ObjectModel.ObservableCollection<ActivityItem> _activity = new();
    private static readonly Brush ActivityNeutral = Freeze(new SolidColorBrush(Color.FromRgb(0xA3, 0xA3, 0xA3)));
    private static readonly Brush ActivityLive = Freeze(new SolidColorBrush(Color.FromRgb(0xE5, 0x48, 0x4D)));
    private static Brush Freeze(Brush b) { b.Freeze(); return b; }
    private string? _lastTrackLogged;

    /// <summary>Adds an entry (newest first). live = red icon (connection / streaming started).</summary>
    private void LogActivity(string glyph, string title, string detail = "", bool live = false)
    {
        _activity.Insert(0, new ActivityItem(DateTime.Now.ToString("HH:mm"), glyph, live ? ActivityLive : ActivityNeutral,
                                              title, detail.Length > 0 ? "  " + detail : ""));
        while (_activity.Count > 100) _activity.RemoveAt(_activity.Count - 1);
        NoActivityText.Visibility = Visibility.Collapsed;
        ActivityCount.Text = _activity.Count.ToString();
    }

    private ClientInfo? _client;
    private bool _mirroring;
    private bool _audioOnly;
    private bool _fullscreen;
    private WindowState _prevState;
    private WindowStyle _prevStyle;

    /// <summary>When false, closing the window hides it to the tray instead of exiting.</summary>
    public bool AllowClose { get; set; }

    private readonly FileShareServer? _share;
    private FileSystemWatcher? _shareWatcher;

    public MainWindow(AirPlayReceiver receiver, AppSettings settings, FileShareServer? share)
    {
        InitializeComponent();
        _receiver = receiver;
        _settings = settings;
        _share = share;

        ReceiverNameText.Text = HintName1.Text = HintName2.Text = settings.ReceiverName;
        NameBox.Text = settings.ReceiverName;
        ActivityList.ItemsSource = _activity;
        MascotLayer.SizeChanged += (_, e) => Puppy.SetArea(e.NewSize.Width);
        ApplyPetSetting();
        ShowOnMirrorToggle.IsChecked = settings.ShowOnMirror;
        StartMinimizedToggle.IsChecked = settings.StartMinimized;
        VolumeBar.Value = settings.Volume;   // applied to the receiver in OnLoaded
        Title = $"AirPlayWin — {settings.ReceiverName}";

        _receiver.Started += () => Ui(() => SetStatus("Esperando conexión", "#22C55E"));
        _receiver.Stopped += rc => Ui(() => SetStatus($"Receptor detenido ({rc})", "#EF4444"));
        _receiver.ClientConnected += c => Ui(() =>
        {
            bool isNew = _client?.DeviceId != c.DeviceId;
            _client = c;
            SetStatus($"Conectado: {c.Name}", "#3B82F6");
            if (isNew) { LogActivity("\uE8EA", c.Name, "se conectó", live: true); Puppy.React(Controls.MascotEvent.Connected); }
        });
        _receiver.ClientDisconnected += () => Ui(OnDisconnected);
        _receiver.MirrorStarted += m => Ui(() => OnMirrorStarted(m));
        _receiver.MirrorStopped += () => Ui(OnMirrorStopped);
        _receiver.AudioStarted += ct => Ui(() => OnAudioStarted(ct));
        _receiver.MetadataChanged += t => Ui(() => OnMetadata(t));
        _receiver.VolumeChanged += v => AppLog.Write($"sender volume {v:F2}");
        _receiver.CoverArtChanged += img => Ui(() => SetCoverArt(img));
        _receiver.ProgressChanged += (p, d) => Ui(() => OnProgress(p, d));
        _receiver.AudioFlushed += () => Ui(OnAudioFlushed);
        _receiver.AudioActivity += (p, ct) => Ui(() => OnAudioActivity(p, ct));
        _receiver.DacpAvailable += (id, ar) => Ui(() => OnDacpAvailable(id, ar));

        _progressTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _progressTimer.Tick += (_, _) => OnProgressTick();

        Video.DoubleClicked += () => Ui(ToggleFullscreen);
        Loaded += OnLoaded;
        SourceInitialized += (_, _) =>
        {
            // dark title bar (Windows 10 2004+ / 11)
            var hwnd = new WindowInteropHelper(this).Handle;
            int on = 1;
            DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref on, sizeof(int));
            int round = 2;   // DWMWCP_ROUND: Windows 11 rounded corners with the custom chrome
            DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
        };
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // The video HWND must exist before the receiver starts: realize it while collapsed.
        Video.Visibility = Visibility.Visible;
        Video.UpdateLayout();
        IntPtr hwnd = Video.VideoHandle;
        Video.Visibility = Visibility.Collapsed;
        AirPlayReceiver.SetLocalVolume(_settings.Volume);

        try
        {
            var opts = new ReceiverOptions { Name = _settings.ReceiverName, VideoDecoder = _settings.VideoDecoder };
            _receiver.Start(opts, hwnd, Path.Combine(AppSettings.LogFolder, "core.log"));
        }
        catch (Exception ex)
        {
            SetStatus("Error al iniciar el receptor", "#EF4444");
            MessageBox.Show(this, "No se pudo iniciar el receptor AirPlay:\n\n" + ex.Message, "AirPlayWin",
                            MessageBoxButton.OK, MessageBoxImage.Error);
        }
        ShowShareStartup();
    }

    // ---------- file sharing ----------

    private bool _shareStarted;

    private async void ShowShareStartup()
    {
        if (_shareStarted) return;
        _shareStarted = true;
        if (_share is null)
        {
            ShareCard.Visibility = Visibility.Collapsed;
            return;
        }
        try
        {
            await _share.StartAsync(_settings.FileSharingPort);
            string url = _share.Url ?? "";
            int q = url.IndexOf("/?", StringComparison.Ordinal);
            ShareUrlText.Text = q > 0 ? url[..q] : "Sin red local";
            ShareUrlText.ToolTip = url;
            QrImage.Source = MakeQr(url);
            _share.FileReceived += (name, size) => Ui(() => OnFileReceived(name, size));
            _shareWatcher = new FileSystemWatcher(_share.Folder) { EnableRaisingEvents = true };
            _shareWatcher.Created += (_, _) => Ui(RefreshRecentFiles);
            _shareWatcher.Deleted += (_, _) => Ui(RefreshRecentFiles);
            _shareWatcher.Renamed += (_, _) => Ui(RefreshRecentFiles);
            RefreshRecentFiles();
        }
        catch (Exception ex)
        {
            AppLog.Write("file share failed: " + ex);
            ShareUrlText.Text = "No se pudo iniciar: " + ex.Message;
        }
    }

    private static System.Windows.Media.Imaging.BitmapImage? MakeQr(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        using var gen = new QRCoder.QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCoder.QRCodeGenerator.ECCLevel.M);
        byte[] png = new QRCoder.PngByteQRCode(data).GetGraphic(8);
        var bmp = new System.Windows.Media.Imaging.BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
        bmp.StreamSource = new MemoryStream(png);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    private sealed record RecentFile(string Name, string SizeText, string Glyph);

    private static string FileGlyph(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" or ".png" or ".gif" or ".heic" or ".webp" or ".bmp" => "\uEB9F",   // photo
        ".mp4" or ".mov" or ".m4v" or ".avi" or ".mkv" => "\uE714",                           // video
        ".mp3" or ".m4a" or ".wav" or ".flac" or ".aac" => "\uE8D6",                          // audio
        ".zip" or ".rar" or ".7z" => "\uF012",                                                 // archive
        ".pdf" or ".doc" or ".docx" or ".txt" or ".xlsx" or ".xls" or ".pptx" => "\uE8A5",   // document
        _ => "\uE7C3",                                                                          // generic file
    };

    private void RefreshRecentFiles()
    {
        if (_share is null) return;
        try
        {
            var items = _share.ListFiles().Take(50).Select(f => new RecentFile(f.Name, FormatSize(f.Size), FileGlyph(f.Name))).ToList();
            RecentFiles.ItemsSource = items;
            NoFilesText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (IOException) { /* folder busy: the next change refreshes it */ }
    }

    private static string FormatSize(long b)
    {
        string[] u = ["B", "KB", "MB", "GB"];
        double v = b; int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return i == 0 ? $"{b} B" : $"{v:0.#} {u[i]}";
    }

    private void OnFileReceived(string name, long size)
    {
        LogActivity("\uE896", "Archivo recibido", $"{name} · {FormatSize(size)}");
        Puppy.React(Controls.MascotEvent.FileReceived);
        RefreshRecentFiles();
        SetStatus($"Archivo recibido: {name}", "#22C55E");
        ((App)Application.Current).NotifyFileReceived(name, FormatSize(size), _share!.Folder);
    }

    private void OpenShareFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_share is not null)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{_share.Folder}\"") { UseShellExecute = true });
    }

    private void AddShareFiles_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = "Archivos para el iPhone" };
        if (dlg.ShowDialog(this) == true) AddToShare(dlg.FileNames);
    }

    private void ShareCard_DragOver(object sender, DragEventArgs e)
    {
        bool files = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = files ? DragDropEffects.Copy : DragDropEffects.None;
        SetDropHighlight(files);
        e.Handled = true;
    }

    private void ShareCard_DragLeave(object sender, DragEventArgs e) => SetDropHighlight(false);

    private void SetDropHighlight(bool on)
    {
        ShareCard.BorderBrush = (Brush)FindResource(on ? "Accent" : "Stroke");
        DropHint.Text = on ? "Suelta para compartir con el iPhone" : "o arrastra archivos aquí para pasarlos al iPhone";
        DropHint.Foreground = (Brush)FindResource(on ? "Accent" : "Subtle");
    }

    private void CopyShareUrl_Click(object sender, RoutedEventArgs e)
    {
        if (_share?.Url is not { } url) return;
        try
        {
            Clipboard.SetText(url);
            SetStatus("Enlace copiado al portapapeles", "#22C55E");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            SetStatus("No se pudo copiar el enlace", "#F59E0B");   // clipboard busy
        }
    }

    private void ShareCard_Drop(object sender, DragEventArgs e)
    {
        SetDropHighlight(false);
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) AddToShare(paths);
    }

    private void AddToShare(IEnumerable<string> paths)
    {
        if (_share is null) return;
        try
        {
            var added = _share.AddFiles(paths);
            RefreshRecentFiles();
            foreach (var n in added) LogActivity("\uE898", "Listo para el iPhone", n);
            if (added.Count > 0)
                SetStatus(added.Count == 1 ? $"Listo para el iPhone: {added[0]}" : $"{added.Count} archivos listos para el iPhone", "#22C55E");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "No se pudieron copiar los archivos:" + Environment.NewLine + ex.Message, "AirPlayWin",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ---------- receiver events (already on UI thread) ----------

    private void OnMirrorStarted(MirrorInfo m)
    {
        LogActivity("\uEC15", "Duplicando pantalla", $"{_client?.Name ?? "iPhone"} · {m.Width}×{m.Height}", live: true);
        _mirroring = true;
        ShowPanel(video: true);
        FullscreenButton.Visibility = Visibility.Visible;
        SetStatus($"Duplicando pantalla{(_client is null ? "" : " de " + _client.Name)}  ·  {m.Width}×{m.Height}", "#3B82F6");
        if (_settings.ShowOnMirror) BringToFront();
    }

    private void OnMirrorStopped()
    {
        if (_mirroring) LogActivity("\uE71A", "Duplicación finalizada");
        _mirroring = false;
        if (_fullscreen) ToggleFullscreen();
        FullscreenButton.Visibility = Visibility.Collapsed;
        ShowPanel(video: false);
        SetStatus(_client is null ? "Esperando conexión" : $"Conectado: {_client.Name}", _client is null ? "#22C55E" : "#3B82F6");
    }

    private void OnAudioStarted(int ct)
    {
        _audioOnly = ct == 2 || ct == 4;   // ALAC/AAC = music; AAC-ELD (8) comes with mirroring
        if (_audioOnly && !_mirroring)
        {
            TrackTitle.Text = "Reproduciendo audio";
            TrackArtist.Text = _client is null ? "" : "desde " + _client.Name;
            TrackAlbum.Text = "";
            ShowPanel(video: false);
            SetStatus($"Audio{(_client is null ? "" : " desde " + _client.Name)}", "#A855F7");
        }
    }

    private void OnMetadata(TrackInfo t)
    {
        string key = $"{t.Title}|{t.Artist}";
        if (!string.IsNullOrWhiteSpace(t.Title) && key != _lastTrackLogged)
        {
            _lastTrackLogged = key;
            LogActivity("\uE8D6", t.Title, t.Artist);
        }
        if (!string.IsNullOrWhiteSpace(t.Title)) TrackTitle.Text = t.Title;
        TrackArtist.Text = t.Artist;
        TrackAlbum.Text = t.Album;
    }

    private void SetCoverArt(byte[]? img)
    {
        System.Windows.Media.Imaging.BitmapImage? bmp = null;
        if (img is { Length: > 0 })
        {
            try
            {
                bmp = new System.Windows.Media.Imaging.BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 480;
                bmp.StreamSource = new MemoryStream(img);
                bmp.EndInit();
                bmp.Freeze();
            }
            catch
            {
                bmp = null;   // unsupported/corrupt image: keep the fallback icon
            }
        }
        CoverBrush.ImageSource = bmp;
        CoverBackdrop.Source = bmp;
        CoverFallback.Visibility = bmp is null ? Visibility.Visible : Visibility.Collapsed;
    }

    // Play/pause state and position come from the audio stream itself (OnAudioActivity):
    // packets flowing = playing, silence > 0.8 s = paused, packet RTP time = what you hear.
    // Progress reports from the iPhone give the duration (and a position before packets flow).

    private void OnProgress(double pos, double dur)
    {
        AppLog.Write($"progress pos={pos:F1} dur={dur:F1}");
        _trackDur = dur;
        ProgressRow.Visibility = dur > 0 ? Visibility.Visible : Visibility.Collapsed;
        if ((DateTime.UtcNow - _lastPacketPos).TotalSeconds > 1)
        {
            _trackPos = pos;
            _trackPosAt = DateTime.UtcNow;
        }
        _progressTimer.Start();
        RenderProgress();
    }

    private void OnAudioFlushed() => AppLog.Write("flush");

    private void OnAudioActivity(double pos, int ct)
    {
        if (ct == 8) return;   // mirroring audio: no track UI
        var now = DateTime.UtcNow;
        _lastActivity = now;
        if (pos >= 0)
        {
            _trackPos = pos;
            _trackPosAt = now;
            _lastPacketPos = now;
        }
        if (!_trackPlaying)
        {
            AppLog.Write($"playing (pos={pos:F1})");
            Puppy.React(Controls.MascotEvent.MusicStarted);
            _trackPlaying = true;
            _trackPosAt = now;
            UpdatePlayPauseIcon();
        }
        _progressTimer.Start();
    }

    private void OnProgressTick()
    {
        if (_trackPlaying && DateTime.UtcNow - _lastActivity > PauseAfterSilence)
        {
            _trackPos = CurrentTrackPos();   // freeze where the audio stopped
            _trackPlaying = false;
            AppLog.Write($"paused (pos={_trackPos:F1})");
            Puppy.React(Controls.MascotEvent.MusicStopped);
            UpdatePlayPauseIcon();
        }
        RenderProgress();
    }

    private double CurrentTrackPos()
    {
        double p = _trackPos + (_trackPlaying ? (DateTime.UtcNow - _trackPosAt).TotalSeconds : 0);
        return Math.Clamp(p, 0, _trackDur > 0 ? _trackDur : p);
    }

    private void RenderProgress()
    {
        DurationText.Text = FormatTime(_trackDur);
        double p = CurrentTrackPos();
        TrackProgress.Value = _trackDur > 0 ? p / _trackDur : 0;
        PositionText.Text = FormatTime(p);
    }

    // ---------- volume (sender's AirPlay volume via DACP) ----------

    // Receiver-side volume: iOS ignores DACP volume requests and does not report its own volume
    // to this receiver, so the slider drives the PC playback gain directly (saved in settings).
    private System.Windows.Threading.DispatcherTimer? _volumeSave;

    private void VolumeBar_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        AirPlayReceiver.SetLocalVolume(e.NewValue);
        _settings.Volume = e.NewValue;
        // persist once the user stops moving it
        _volumeSave ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _volumeSave.Tick -= VolumeSave_Tick;
        _volumeSave.Tick += VolumeSave_Tick;
        _volumeSave.Stop();
        _volumeSave.Start();
    }

    private void VolumeSave_Tick(object? sender, EventArgs e)
    {
        _volumeSave!.Stop();
        _settings.Save();
        AppLog.Write($"volume set to {_settings.Volume:F2}");
    }

    private static string FormatTime(double s)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, s));
        return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
    }

    // ---------- remote control (DACP) ----------

    private async void OnDacpAvailable(string dacpId, string activeRemote)
    {
        var remote = new DacpRemote(dacpId, activeRemote);
        _remote = remote;
        SetRemoteEnabled(false);
        bool ok = await remote.ResolveAsync();
        if (_remote != remote) return;   // superseded by a newer connection
        SetRemoteEnabled(ok);
    }

    private void SetRemoteEnabled(bool on)
    {
        RemoteButtons.IsEnabled = on;
        RemoteButtons.Opacity = on ? 1 : 0.4;
        RemoteButtons.ToolTip = on ? null : "Buscando el control remoto del iPhone…";
    }

    private void UpdatePlayPauseIcon() => PlayPauseIcon.Text = _trackPlaying ? "\uE769" : "\uE768";

    private async void PlayPauseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_remote is null) return;
        // state follows the audio stream (packets stop/resume) within ~0.8 s
        if (!await _remote.PlayPauseAsync()) RemoteFailed();
    }

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_remote is not null && !await _remote.NextAsync()) RemoteFailed();
    }

    private async void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        if (_remote is not null && !await _remote.PreviousAsync()) RemoteFailed();
    }

    private void RemoteFailed() => SetStatus("El iPhone no respondió al control remoto", "#F59E0B");

    private void ResetTrack()
    {
        _progressTimer.Stop();
        _trackPlaying = false;
        _trackPos = _trackDur = 0;
        ProgressRow.Visibility = Visibility.Collapsed;
        SetCoverArt(null);
    }

    private void OnDisconnected()
    {
        if (_client is not null) { LogActivity("\uE8EA", _client.Name, "se desconectó"); Puppy.React(Controls.MascotEvent.Disconnected); }
        Puppy.React(Controls.MascotEvent.MusicStopped);
        _lastTrackLogged = null;
        _client = null;
        _audioOnly = false;
        _remote = null;
        SetRemoteEnabled(false);
        ResetTrack();
        if (!_mirroring) ShowPanel(video: false);
        SetStatus("Esperando conexión", "#22C55E");
    }

    // ---------- UI helpers ----------

    private void ShowPanel(bool video)
    {
        Video.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
        UpdateMascotVisibility();
        AudioPanel.Visibility = !video && _audioOnly && _client is not null ? Visibility.Visible : Visibility.Collapsed;
        IdlePanel.Visibility = !video && AudioPanel.Visibility != Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
    }

    // Palette is black/white with red as the only accent: the semantic colors used by callers
    // map to white (idle/ok), red (live: connected/streaming, or attention) and gray.
    private static readonly Dictionary<string, string> StatusPalette = new(StringComparer.OrdinalIgnoreCase)
    {
        ["#22C55E"] = "#FAFAFA",   // ok / waiting
        ["#3B82F6"] = "#E5484D",   // connected / mirroring (live)
        ["#A855F7"] = "#E5484D",   // audio (live)
        ["#EF4444"] = "#E5484D",   // error
        ["#F59E0B"] = "#E5484D",   // warning
    };

    private void SetStatus(string text, string color)
    {
        StatusText.Text = text;
        string mapped = StatusPalette.TryGetValue(color, out var c) ? c : color;
        StatusDot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(mapped));
    }

    public void BringToFront()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;   // reliable foreground without stealing permanently
        Topmost = false;
        Focus();
    }

    private void ToggleFullscreen()
    {
        if (!_fullscreen)
        {
            _prevState = WindowState;
            _prevStyle = WindowStyle;
            _fullscreen = true;               // before the state change, so StateChanged skips the margin
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Normal;   // needed so Maximized covers the taskbar
            WindowState = WindowState.Maximized;
            TopBar.Visibility = Visibility.Collapsed;
        }
        else
        {
            _fullscreen = false;
            WindowStyle = _prevStyle;
            WindowState = _prevState;
            TopBar.Visibility = Visibility.Visible;
        }
        UpdateChromeForState();
    }

    // ---------- custom title bar ----------

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaxRestore_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void CloseWindow_Click(object sender, RoutedEventArgs e) => Close();   // hides to tray (OnClosing)

    private void Window_StateChanged(object? sender, EventArgs e) => UpdateChromeForState();

    private void UpdateChromeForState()
    {
        bool max = WindowState == WindowState.Maximized;
        MaxRestoreIcon.Text = max ? "\uE923" : "\uE922";
        // with WindowChrome a maximized window overhangs the screen by the resize border: compensate
        RootGrid.Margin = max && !_fullscreen
            ? new Thickness(SystemParameters.WindowResizeBorderThickness.Left + 1.5,
                            SystemParameters.WindowResizeBorderThickness.Top + 1.5,
                            SystemParameters.WindowResizeBorderThickness.Right + 1.5,
                            SystemParameters.WindowResizeBorderThickness.Bottom + 1.5)
            : new Thickness(0);
    }

    // ---------- mascot ----------

    private void PetToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.PetEnabled = !_settings.PetEnabled;
        _settings.Save();
        ApplyPetSetting();
    }

    private void ApplyPetSetting()
    {
        bool on = _settings.PetEnabled;
        PetToggleButton.Opacity = on ? 1 : 0.45;
        PetToggleButton.ToolTip = on ? "Ocultar la mascota" : "Mostrar la mascota";
        // reserve a "floor" strip for the puppy below the dashboard
        IdlePanel.Margin = new Thickness(20, 4, 20, on ? 92 : 20);
        UpdateMascotVisibility();
    }

    private void UpdateMascotVisibility() =>
        MascotLayer.Visibility = _settings.PetEnabled && Video.Visibility != Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;

    private void SettingsToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.ShowOnMirror = ShowOnMirrorToggle.IsChecked == true;
        _settings.StartMinimized = StartMinimizedToggle.IsChecked == true;
        _settings.Save();
    }

    private void FullscreenButton_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11 && _mirroring) { ToggleFullscreen(); e.Handled = true; }
        else if (e.Key == Key.Escape && _fullscreen) { ToggleFullscreen(); e.Handled = true; }
    }

    private void SaveNameButton_Click(object sender, RoutedEventArgs e)
    {
        string name = NameBox.Text.Trim();
        if (name.Length == 0 || name == _settings.ReceiverName) return;
        _settings.ReceiverName = name;
        _settings.Save();
        ((App)Application.Current).Restart();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;   // keep receiving in the background (tray)
            if (_fullscreen) ToggleFullscreen();
            Hide();
            ((App)Application.Current).NotifyHiddenToTray();
            return;
        }
        base.OnClosing(e);
    }

    private void Ui(Action a) => Dispatcher.BeginInvoke(a);
}
