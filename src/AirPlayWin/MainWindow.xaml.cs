using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using AirPlayWin.Commands;
using AirPlayWin.FileShare;
using AirPlayWin.Native;
using AirPlayWin.Services;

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
    private readonly MediaControls? _media;
    private DateTime _lastSmtcTimeline;
    private bool _recording;
    private DateTime _recordingSince;
    private string? _recordingBase;
    private readonly System.Windows.Threading.DispatcherTimer _recordTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private Rect? _preFitBounds;
    private System.Windows.Threading.DispatcherTimer? _pinTimer;

    // ---------- «Actividad»: events of this session + the shared folder's files, in one list ----------
    private readonly List<FeedEntry> _events = new();
    private List<FeedEntry> _files = new();
    /// <summary>Who put a shared file there this session («Recibido del iPhone» / «Listo para el iPhone») and when: a copied
    /// file keeps its old LastWriteTime, but it belongs where it was added.</summary>
    private readonly Dictionary<string, (string Origin, DateTime At)> _fileOrigin = new(StringComparer.OrdinalIgnoreCase);
    private string? _lastTrackLogged;

    /// <summary>Adds an event. Live = green icon (connected, streaming); Alert = red (recording, PIN, update).</summary>
    private void LogActivity(string glyph, string title, string detail = "", FeedTone tone = FeedTone.Neutral)
    {
        _events.Add(new FeedEntry(DateTime.Now, glyph, title, detail, tone));
        if (_events.Count > 100) _events.RemoveAt(0);
        RefreshFeed();
    }

    private void RefreshFeed()
    {
        var rows = ActivityFeed.Build(_events, _files, DateTime.Now);
        FeedList.ItemsSource = rows;
        NoActivityText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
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

        ReceiverNameText.Text = HintName.Text = settings.ReceiverName;
        RefreshFeed();
        SetActivityCollapsed(settings.ActivityCollapsed);
        VolumeBar.Value = settings.Volume;   // applied to the receiver in OnLoaded
        Title = $"AirPlayWin — {settings.ReceiverName}";

        _receiver.Started += () => Ui(() => SetStatus("Esperando conexión", "#22C55E"));
        _receiver.Stopped += rc => Ui(() => SetStatus($"Receptor detenido ({rc})", "#EF4444"));
        _receiver.ClientConnected += c => Ui(() =>
        {
            bool isNew = _client?.DeviceId != c.DeviceId;
            _client = c;
            SetStatus($"Conectado: {c.Name}", "#3B82F6");
            if (isNew) LogActivity("\uE8EA", c.Name + " se conectó", "Conectado por AirPlay", FeedTone.Live);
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
        _receiver.PinRequested += pin => Ui(() => ShowPin(pin));
        _receiver.RecordingChanged += (on, path) => Ui(() => OnRecordingChanged(on, path));
        _receiver.VideoPlayStarted += url => Ui(() => OnVideoPlayStarted(url));
        _receiver.VideoPlayStopped += () => Ui(OnMirrorStopped);
        _recordTimer.Tick += (_, _) =>
        {
            RecordTime.Text = "REC " + FormatTime((DateTime.UtcNow - _recordingSince).TotalSeconds);
            RefreshToolbar();
        };
        try
        {
            _media = new MediaControls();
            _media.ButtonPressed += b => Ui(() => OnMediaKey(b));
        }
        catch (Exception ex)
        {
            AppLog.Write("SMTC unavailable: " + ex.Message);
        }

        _progressTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _progressTimer.Tick += (_, _) => OnProgressTick();

        Video.DoubleClicked += () => Ui(ToggleFullscreen);
        SetUpCommands();
        SetUpSettingsPanel();
        SetUpMirrorToolbar();
        SizeChanged += (_, _) => FitToolbar();
        // portrait mirroring + recording leaves the status no room for a word: hide it (REC says what's going on)
        TopBar.LayoutUpdated += (_, _) =>
        {
            var vis = StatusColumn.ActualWidth >= 96 ? Visibility.Visible : Visibility.Hidden;
            if (StatusPill.Visibility != vis) StatusPill.Visibility = vis;
        };
        Loaded += OnLoaded;
        SourceInitialized += (_, _) =>
        {
            // dark title bar (Windows 10 2004+ / 11)
            var hwnd = new WindowInteropHelper(this).Handle;
            int on = 1;
            DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref on, sizeof(int));
            int round = 2;   // DWMWCP_ROUND: Windows 11 rounded corners with the custom chrome
            DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
            RegisterGlobalHotkeys(hwnd);
        };
        Closed += (_, _) => { _hotkeys?.Dispose(); _hotkeys = null; };
    }

    private const int MicHotkeyId = 1;
    private const uint VkM = 0x4D;
    private GlobalHotkeys? _hotkeys;

    /// <summary>Ctrl+Alt+M toggles the PC microphone from anywhere. If another app owns it, the app just goes on without.</summary>
    private void RegisterGlobalHotkeys(IntPtr hwnd)
    {
        _hotkeys = new GlobalHotkeys();
        _hotkeys.Pressed += id =>
        {
            if (id == MicHotkeyId) _ = RunCommandAsync("mic");   // same path as the click: activity, status, quick bar
        };
        if (!_hotkeys.Register(hwnd, MicHotkeyId, GlobalHotkeys.ModControl | GlobalHotkeys.ModAlt | GlobalHotkeys.ModNoRepeat, VkM))
            AppLog.Write("Ctrl+Alt+M is taken by another app: the microphone shortcut is off");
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
        // the "online" dot breathes, unless Windows animations are off (reduce motion)
        if (SystemParameters.ClientAreaAnimation) ((System.Windows.Media.Animation.Storyboard)FindResource("Breathe")).Begin(this, true);

        try
        {
            var opts = new ReceiverOptions
            {
                Name = _settings.ReceiverName,
                VideoDecoder = _settings.VideoDecoder,
                RequirePin = _settings.RequirePin,
                PinRegisterFile = AppSettings.PairingRegisterPath,
                AudioSink = AudioDevices.SinkFor(_settings.AudioDeviceId = AudioDevices.Normalize(_settings.AudioDeviceId)),
            };
            _receiver.Start(opts, hwnd, Path.Combine(AppSettings.LogFolder, "core.log"));
        }
        catch (Exception ex)
        {
            SetStatus("Error al iniciar el receptor", "#EF4444");
            MessageBox.Show(this, "No se pudo iniciar el receptor AirPlay:\n\n" + ex.Message, "AirPlayWin",
                            MessageBoxButton.OK, MessageBoxImage.Error);
        }
        ShowShareStartup();
        _ = CheckForUpdatesAsync();
#if DEBUG
        // test only (Debug builds): show the video area (the native window's plain grey placeholder) as if a phone were
        // mirroring, so the floating bar can be checked without an iPhone. Release builds don't know this flag.
        // --test-recording-ui adds the recording state (title bar REC, the bar's stop button) without a stream to record
        string[] args = Environment.GetCommandLineArgs();
        if (args.Contains(TestMirrorUiArg))
            Dispatcher.BeginInvoke(() =>
            {
                OnMirrorStarted(new MirrorInfo(1170, 2532, "test"));
                if (args.Contains(TestRecordingUiArg)) OnRecordingChanged(true, Path.Combine(Path.GetTempPath(), "AirPlayWin UI test"));
            }, System.Windows.Threading.DispatcherPriority.Loaded);
#endif
    }

#if DEBUG
    private const string TestMirrorUiArg = "--test-mirror-ui", TestRecordingUiArg = "--test-recording-ui";
#endif

    private PushTriggers? _pushTriggers;

    // ---------- audio output switched from the phone ----------

    private sealed class AppAudioOutput(MainWindow owner) : FileShare.IAppAudioOutput
    {
        public string DeviceId => owner._settings.AudioDeviceId;

        public void SetDevice(string deviceId)
        {
            int n = AirPlayReceiver.SetAudioDevice(deviceId);
            AppLog.Write($"app audio output -> {(deviceId.Length == 0 ? "default" : deviceId)} ({n})");
            owner._settings.AudioDeviceId = deviceId;          // reported right away by /api/audio
            owner.Dispatcher.BeginInvoke(() => owner._settings.Save());
        }
    }

    // ---------- file sharing ----------

    private bool _shareStarted;

    private async void ShowShareStartup()
    {
        if (_shareStarted) return;
        _shareStarted = true;
        if (_share is null)
        {
            PairCard.Visibility = ShareFooter.Visibility = Visibility.Collapsed;
            return;
        }
        try
        {
            await _share.StartAsync(_settings.FileSharingPort);
            string url = _share.Url ?? "";
            int q = url.IndexOf("/?", StringComparison.Ordinal);
            // show the stable mDNS address (the QR still uses the IP: it works even if .local isn't resolvable)
            ShareUrlText.Text = _share.HostUrl ?? (q > 0 ? url[..q] : "Sin red local");
            ShareUrlText.ToolTip = q > 0 ? $"{_share.HostUrl}\n{url[..q]}" : url;
            QrImage.Source = MakeQr(url);
            ShowPairCode(_share.PairCode);
            _share.PairCodeChanged += code => Ui(() => ShowPairCode(code));
            _share.DevicePaired += device => Ui(() =>
            {
                LogActivity("\uE8EA", device + " vinculado", "Puede enviar archivos sin escanear", FeedTone.Live);
                SetStatus($"{device} vinculado", "#3B82F6");
            });
            _pairTimer.Tick += (_, _) => UpdatePairCountdown();
            _pairTimer.Start();
            _share.FileReceived += (name, size) => Ui(() => OnFileReceived(name, size));
            _share.GetPcClipboard = () => Dispatcher.InvokeAsync(() =>
            {
                try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; }
                catch (System.Runtime.InteropServices.ExternalException) { return null; }
            }).Task;
            _share.ClipboardReceived += text => Ui(() => OnClipboardFromPhone(text));
            _share.GetPcClipboardImage = () => Dispatcher.InvokeAsync(ClipboardImagePng).Task;
            _share.SetPcClipboardImage = bytes => Dispatcher.InvokeAsync(() => OnClipboardImageFromPhone(bytes)).Task;
            _share.AppAudio = new AppAudioOutput(this);
            _share.RemoteControlAllowed = () => _settings.AllowRemoteControl;
            _pushTriggers = new PushTriggers(_settings.ReceiverName, Environment.GetCommandLineArgs().Contains(StartupManager.AutostartArg));
            _share.ActionRun += name => Ui(() => LogActivity("\uE768", name, "Acción desde el iPhone"));
            _share.TaskEnded += name => Ui(() => LogActivity("\uE711", name + " cerrado", "Desde el iPhone"));
            _share.LinkOpened += url => Ui(() => LogActivity("\uE774", "Enlace abierto", url));
            PcClip.ClipSaved += file =>
            {
                Ui(() => LogActivity("\uE714", "Clip guardado", file.Name));
                _ = WebPush.NotifyAsync("Clip guardado", file.Name, tag: "clip");
            };
            PcPower.Changed += text => Ui(() => LogActivity("\uE7E8", text, "Desde el iPhone"));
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

    private readonly System.Windows.Threading.DispatcherTimer _pairTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    /// <summary>The 6-digit code as separate boxes (3 + 3), like the approved mock-up.</summary>
    private void ShowPairCode(string code)
    {
        PairDigits.Children.Clear();
        for (int i = 0; i < code.Length; i++)
        {
            var box = new System.Windows.Controls.Border { Style = (Style)FindResource("CodeDigit") };
            if (code.Length == 6 && i == 3) box.Margin = new Thickness(8, 0, 6, 0);
            box.Child = new System.Windows.Controls.TextBlock { Text = code[i].ToString(), Style = (Style)FindResource("CodeDigitText") };
            PairDigits.Children.Add(box);
        }
        System.Windows.Automation.AutomationProperties.SetHelpText(PairDigits, code);
        UpdatePairCountdown();
    }

    private void UpdatePairCountdown()
    {
        if (_share is null) return;
        var left = _share.PairCodeExpires - DateTime.UtcNow;
        PairCountdown.Text = left > TimeSpan.Zero ? $" · cambia en {(int)left.TotalMinutes}:{left.Seconds:00}" : "";
    }

    private static System.Windows.Media.Imaging.BitmapImage? MakeQr(string text) => Services.QrImage.Make(text);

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
            // all files first, then the 50 newest by their activity time (an old file added just now is new here)
            _files = _share.ListFiles().Select(f =>
            {
                bool known = _fileOrigin.TryGetValue(f.Name, out var o);
                string glyph = !known ? FileGlyph(f.Name) : o.Origin == FromPhone ? "\uE896" : "\uE898";   // download / upload
                return new FeedEntry(ActivityFeed.FileTime(f.Modified, known ? o.At : null), glyph, f.Name,
                                     $"{(known ? o.Origin : "En la carpeta compartida")} · {FormatSize(f.Size)}");
            }).OrderByDescending(e => e.When).Take(50).ToList();
            RefreshFeed();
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

    private const string FromPhone = "Recibido del iPhone", ToPhone = "Listo para el iPhone";

    private void OnFileReceived(string name, long size)
    {
        _fileOrigin[name] = (FromPhone, DateTime.Now);   // the file itself is the activity entry
        RefreshRecentFiles();
        SetStatus($"Archivo recibido: {name}", "#22C55E");
        ((App)Application.Current).NotifyFileReceived(name, FormatSize(size), _share!.Folder);
    }

    private static byte[]? ClipboardImagePng()
    {
        try
        {
            if (!Clipboard.ContainsImage()) return null;
            var img = Clipboard.GetImage();
            if (img is null) return null;
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(img));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        }
        catch (Exception ex) { AppLog.Write("clipboard image read failed: " + ex.Message); return null; }
    }

    private bool OnClipboardImageFromPhone(byte[] bytes)
    {
        try
        {
            // HEIC needs the Windows "HEIF Image Extensions"; JPG/PNG always work
            var frame = System.Windows.Media.Imaging.BitmapDecoder.Create(new MemoryStream(bytes),
                System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];
            Clipboard.SetImage(frame);
            LogActivity("\uE77F", "Imagen del iPhone copiada", $"{frame.PixelWidth}×{frame.PixelHeight} · pégala con Ctrl+V");
            SetStatus("Imagen del iPhone copiada al portapapeles", "#22C55E");
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write("clipboard image from phone failed: " + ex.Message);
            return false;
        }
    }

    private void OnClipboardFromPhone(string text)
    {
        try
        {
            Clipboard.SetText(text);
            string preview = text.Replace('\n', ' ').Trim();
            if (preview.Length > 48) preview = preview[..48] + "…";
            LogActivity("\uE77F", "Texto del iPhone copiado", preview);
            SetStatus("Texto del iPhone copiado al portapapeles", "#22C55E");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            SetStatus("No se pudo usar el portapapeles", "#F59E0B");
        }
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

    private void ShareDrop_DragOver(object sender, DragEventArgs e)
    {
        bool files = _share is not null && e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = files ? DragDropEffects.Copy : DragDropEffects.None;
        SetDropHighlight(files);
        e.Handled = true;
    }

    private void ShareDrop_DragLeave(object sender, DragEventArgs e) => SetDropHighlight(false);

    private void SetDropHighlight(bool on)
    {
        ActivityColumn.BorderBrush = (Brush)FindResource(on ? "Fg" : "Stroke");
        ActivityColumn.BorderThickness = on ? new Thickness(2) : new Thickness(1, 0, 0, 0);
        DropHint.Text = on ? "Suelta para compartir con el iPhone" : "o arrastra archivos aquí para pasarlos al iPhone";
        DropHint.Foreground = (Brush)FindResource(on ? "Fg" : "Muted");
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

    private void ShareDrop_Drop(object sender, DragEventArgs e)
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
            foreach (var n in added) _fileOrigin[n] = (ToPhone, DateTime.Now);
            RefreshRecentFiles();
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
        HidePin();
        SetMirrorTools(true, canRecord: true);
        FitWindowTo(m.Width, m.Height);
        LogActivity("\uEC15", "Duplicando pantalla", $"{_client?.Name ?? "iPhone"} · {m.Width}×{m.Height}", FeedTone.Live);
        _mirroring = true;
        ShowPanel(video: true);
        SetStatus($"Duplicando pantalla{(_client is null ? "" : " de " + _client.Name)}  ·  {m.Width}×{m.Height}", "#3B82F6");
        if (_settings.ShowOnMirror) BringToFront();
        ShowToolbarOnce();
    }

    private void OnMirrorStopped()
    {
        SetMirrorTools(false, canRecord: false);
        if (Topmost) ToggleTopmost();
        RestoreWindowFit();
        if (_mirroring) LogActivity("\uE71A", "Duplicación finalizada");
        _mirroring = false;
        if (_fullscreen) ToggleFullscreen();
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
        _media?.SetTrack(t.Title, t.Artist, t.Album);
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
        _media?.SetCover(bmp is null ? null : img);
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
            _media?.SetPlaying(true);
            _trackPlaying = true;
            _trackPosAt = now;
            UpdatePlayPauseIcon();
        }
        _progressTimer.Start();
    }

    private void OnProgressTick()
    {
        if (_media is not null && _trackDur > 0 && DateTime.UtcNow - _lastSmtcTimeline > TimeSpan.FromSeconds(1))
        {
            _lastSmtcTimeline = DateTime.UtcNow;
            _media.SetTimeline(CurrentTrackPos(), _trackDur);
        }
        if (_trackPlaying && DateTime.UtcNow - _lastActivity > PauseAfterSilence)
        {
            _trackPos = CurrentTrackPos();   // freeze where the audio stopped
            _trackPlaying = false;
            AppLog.Write($"paused (pos={_trackPos:F1})");
            _media?.SetPlaying(false);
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
        if (_client is not null) LogActivity("\uE8EA", _client.Name + " se desconectó");
        _lastTrackLogged = null;
        _client = null;
        _audioOnly = false;
        _remote = null;
        SetRemoteEnabled(false);
        _media?.Clear();
        HidePin();
        ResetTrack();
        if (!_mirroring) ShowPanel(video: false);
        SetStatus("Esperando conexión", "#22C55E");
    }

    // ---------- UI helpers ----------

    private void ShowPanel(bool video)
    {
        Video.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
        bool hadFocus = IsKeyboardFocusWithin;
        // the tool bar and «Actividad» would squeeze the iPhone-shaped window; Ctrl+K still works over the video
        CommandBar.Visibility = video ? Visibility.Collapsed : Visibility.Visible;
        SettingsCaptionButton.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
        // no room next to the iPhone-shaped video: «Ayuda» and the update pill wait (both are in Ctrl+K)
        HelpCaptionButton.Visibility = video ? Visibility.Collapsed : Visibility.Visible;
        UpdateButton.Visibility = _updateShown && !video ? Visibility.Visible : Visibility.Collapsed;
        ActivityColumn.Visibility = !video && !_settings.ActivityCollapsed ? Visibility.Visible : Visibility.Collapsed;
        AudioPanel.Visibility = !video && _audioOnly && _client is not null ? Visibility.Visible : Visibility.Collapsed;
        IdlePanel.Visibility = !video && AudioPanel.Visibility != Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
        LayOutSettings();
        UpdateToolbarAvailability();
        // the focused element may have just collapsed (a quick bar button): keep Ctrl+K / F11 alive on the window
        if (hadFocus && Keyboard.FocusedElement is not UIElement { IsVisible: true }) Focus();
    }

    // Callers pass a semantic colour; the dot uses the theme tokens: green = online / connected / done, amber = warning,
    // red only for what needs attention (errors, recording). The text always says it too.
    private static readonly Dictionary<string, string> StatusPalette = new(StringComparer.OrdinalIgnoreCase)
    {
        ["#22C55E"] = "Green",    // online, waiting / ok
        ["#3B82F6"] = "Green",    // connected / mirroring
        ["#A855F7"] = "Green",    // audio
        ["#EF4444"] = "Accent",   // error, recording
        ["#F59E0B"] = "Amber",    // warning
    };

    private void SetStatus(string text, string color)
    {
        StatusText.Text = text;
        StatusText.ToolTip = text;   // the pill trims long texts
        System.Windows.Automation.AutomationProperties.SetName(StatusText, text);
        StatusDot.Fill = (Brush)FindResource(StatusPalette.TryGetValue(color, out var key) ? key : "StatusUnknown");
        // portrait mirroring can hide the pill (no room): say errors and warnings through the tray instead
        if (StatusPill.Visibility != Visibility.Visible && IsVisible && key is "Accent" or "Amber" && !_recordingStatusText.Equals(text))
            (Application.Current as App)?.NotifyStatus(text, key == "Accent");
    }
    private const string _recordingStatusText = "Grabando la pantalla";

    /// <summary>Shows the window from the tray / minimized / hidden state, inside a visible monitor, in front.</summary>
    public void BringToFront()
    {
        if (!IsVisible) Show();
        var hwnd = new WindowInteropHelper(this).Handle;
        if (WindowState == WindowState.Minimized || NativeWin.IsIconic(hwnd))
        {
            WindowState = WindowState.Normal;
            NativeWin.ShowWindow(hwnd, NativeWin.SW_RESTORE);
        }
        EnsureOnScreen(hwnd);
        Activate();
        Topmost = true;   // reliable foreground without stealing permanently
        Topmost = false;
        if (!NativeWin.SetForegroundWindow(hwnd) || NativeWin.GetForegroundWindow() != hwnd)
        {
            // Windows refuses foreground changes from a background process unless there was recent input:
            // a synthetic Alt tap counts as input (same trick as the "Windows" remote)
            PcInput.TapAlt();
            if (!NativeWin.SetForegroundWindow(hwnd) || NativeWin.GetForegroundWindow() != hwnd)
            {
                // last resort: share the input state of the window in front for a moment, then take the focus
                IntPtr fg = NativeWin.GetForegroundWindow();
                uint fgThread = NativeWin.GetWindowThreadProcessId(fg, out _), me = NativeWin.GetCurrentThreadId();
                bool attached = fgThread != 0 && fgThread != me && NativeWin.AttachThreadInput(me, fgThread, true);
                NativeWin.BringWindowToTop(hwnd);
                NativeWin.SetForegroundWindow(hwnd);
                if (attached) NativeWin.AttachThreadInput(me, fgThread, false);
            }
        }
        Focus();
    }

    /// <summary>
    /// Moves the window back into a monitor's work area when (most of) it is outside every monitor: a
    /// disconnected/turned-off screen, or WPF keeping the -32000 "minimized" position after Hide()/Show().
    /// </summary>
    private void EnsureOnScreen(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || _fullscreen) return;
        if (!NativeWin.GetWindowRect(hwnd, out var r)) return;
        IntPtr mon = NativeWin.MonitorFromRect(ref r, NativeWin.MONITOR_DEFAULTTONEAREST);
        var info = new NativeWin.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeWin.MONITORINFO>() };
        if (!NativeWin.GetMonitorInfo(mon, ref info)) return;
        var work = info.rcWork;
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        int ix = Math.Max(0, Math.Min(r.Right, work.Right) - Math.Max(r.Left, work.Left));
        int iy = Math.Max(0, Math.Min(r.Bottom, work.Bottom) - Math.Max(r.Top, work.Top));
        bool titleBarReachable = r.Top >= work.Top - 8 && r.Top < work.Bottom - 40 && ix >= 120;
        if (w > 0 && h > 0 && (long)ix * iy >= (long)w * h / 2 && titleBarReachable) return;   // already visible enough

        if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
        int ww = Math.Min(Math.Max(w, 480), work.Right - work.Left);
        int wh = Math.Min(Math.Max(h, 360), work.Bottom - work.Top);
        int x = work.Left + (work.Right - work.Left - ww) / 2;
        int y = work.Top + (work.Bottom - work.Top - wh) / 2;
        NativeWin.SetWindowPos(hwnd, IntPtr.Zero, x, y, ww, wh, NativeWin.SWP_NOZORDER | NativeWin.SWP_NOACTIVATE);
        AppLog.Write($"window was off-screen ({r.Left},{r.Top} {w}x{h}); moved to {x},{y} {ww}x{wh}");
    }

    private static class NativeWin
    {
        public const int SW_RESTORE = 9;
        public const uint MONITOR_DEFAULTTONEAREST = 2, SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;
        public const uint WDA_NONE = 0, WDA_EXCLUDEFROMCAPTURE = 0x11;
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        public const uint GA_ROOT = 2;
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")] public static extern int DwmFlush();
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr MonitorFromRect(ref RECT r, uint flags);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO info);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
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
        RefreshToolbar();
    }

    // ---------- custom title bar ----------

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaxRestore_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void CloseWindow_Click(object sender, RoutedEventArgs e) => Close();   // hides to tray (OnClosing)

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        UpdateChromeForState();
        LayOutSettings();   // back to Normal: grow for / give back the settings column now
        UpdateToolbarAvailability();   // minimized: the bar goes too
    }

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

    private void Help_Click(object sender, RoutedEventArgs e) => AppLinks.Open(AppLinks.Help);

    // ---------- settings side panel ----------
    // Review focus 5 (native video airspace): nothing WPF can be drawn over the video HWND. Idle, the panel slides in over
    // «Actividad» (plain WPF). While the video shows, SettingsSpace gives the panel its own column, so the video is pushed
    // left instead of covered, and the window grows by the panel's width to keep the video's size; full screen is left
    // first. The panel never overlaps the VideoHost.

    private IInputElement? _focusBeforeSettings;
    private double _widenedForSettings;   // how much the window grew to make room for the panel next to the video
    private double _shiftedForSettings;   // how far it moved left to stay on screen while growing

    private void SetUpSettingsPanel()
    {
        Settings.CheckForUpdates = () => CheckForUpdatesAsync(manual: true);
        Settings.CloseRequested += restart =>
        {
            CloseSettings();
            if (!restart) return;
            if (MessageBox.Show(this, "Algunos cambios se aplican al reiniciar el receptor. ¿Reiniciar ahora?", "AirPlayWin",
                                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                ((App)Application.Current).Restart();
                return;
            }
            // the receiver still announces the name it started with: show that one, and say when the new one applies,
            // without hiding the live state (connected, mirroring, an error): a note in «Actividad» and on the status, and
            // the status line itself only while nothing else is going on
            if (_settings.ReceiverName == ReceiverNameText.Text) { StatusPill.ToolTip = null; return; }
            string note = $"El nombre «{_settings.ReceiverName}» se usará al reiniciar";
            LogActivity("\uE8AC", "Nombre nuevo al reiniciar", $"«{_settings.ReceiverName}» se usará al reiniciar el receptor");
            StatusPill.ToolTip = note;
            if (_client is null && !_mirroring && !_recording) SetStatus(note, "#F59E0B");   // idle: nothing live to hide
        };
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (Settings.IsOpen) CloseSettings();   // the button toggles; closing this way discards, like Esc
        else OpenSettings();
    }

    private void OpenSettings()
    {
        if (_fullscreen) ToggleFullscreen();   // full screen has no room for a panel next to the video
        if (Palette.IsOpen) Palette.Close();
        if (Settings.IsOpen) { Settings.FocusFirst(); return; }
        if (!IsVisible || WindowState == WindowState.Minimized) BringToFront();
        _focusBeforeSettings = Keyboard.FocusedElement;
        Settings.Open(_settings, animate: Video.Visibility != Visibility.Visible);
        LayOutSettings();
    }

    private void CloseSettings()
    {
        if (!Settings.IsOpen) return;
        Settings.Close(animate: Video.Visibility != Visibility.Visible);
        LayOutSettings();
        if (_focusBeforeSettings is UIElement { IsVisible: true, Focusable: true } el && !Settings.IsAncestorOf((DependencyObject)el)) el.Focus();
        else if (SettingsButton.IsVisible) SettingsButton.Focus();
        else Focus();
        _focusBeforeSettings = null;
    }

    /// <summary>Gives the open panel its own column while the video shows (never over the native HWND), else none.</summary>
    /// Also called when the window returns to Normal: the Normal size is only grown / given back in that state, so
    /// closing the panel while maximized or in full screen still restores the size and position afterwards.
    private void LayOutSettings()
    {
        bool room = Settings.IsOpen && Video.Visibility == Visibility.Visible;
        double want = room ? Settings.Width : 0;
        if (SettingsSpace.Width.Value != want) SettingsSpace.Width = new GridLength(want);
        if (WindowState != WindowState.Normal || _fullscreen) return;
        if (room && _widenedForSettings == 0)
        {
            // grow the window instead of shrinking the video (as far as the screen allows)
            var work = SystemParameters.WorkArea;
            double add = Math.Min(want, Math.Max(0, work.Width - Width));
            if (add <= 0) return;
            double left = Left;
            Width += add;
            if (Left + Width > work.Right) Left = Math.Max(work.Left, work.Right - Width);
            _widenedForSettings = add;
            _shiftedForSettings = left - Left;
        }
        else if (!room && _widenedForSettings > 0)
        {
            Width = Math.Max(MinWidth, Width - _widenedForSettings);
            Left += _shiftedForSettings;
            _widenedForSettings = _shiftedForSettings = 0;
        }
    }

    // ---------- «Actividad» column (collapsible) and the tool bar at narrow widths ----------

    private void ToggleActivity_Click(object sender, RoutedEventArgs e)
    {
        bool collapse = !_settings.ActivityCollapsed;
        SetActivityCollapsed(collapse);
        // keep the keyboard where the user is: on the button that brings it back / the one that hides it again
        Dispatcher.BeginInvoke(() => (collapse ? ShowActivityButton : FoldActivityButton).Focus(),
                               System.Windows.Threading.DispatcherPriority.Input);
        try { _settings.Save(); }
        catch (Exception ex) { AppLog.Write("save activity column state failed: " + ex.Message); }
    }

    private void SetActivityCollapsed(bool collapsed)
    {
        _settings.ActivityCollapsed = collapsed;
        ShowActivityButton.Visibility = collapsed ? Visibility.Visible : Visibility.Collapsed;
        ActivityColumn.Visibility = !collapsed && Video.Visibility != Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Narrow windows: a shorter search field and «Ajustes» as an icon; the quick bar compacts itself.</summary>
    private void FitToolbar()
    {
        double w = ActualWidth;
        SearchButton.Width = w >= 1180 ? 280 : 244;   // 244: «Buscar funciones» + Ctrl K still fit
        SettingsLabel.Visibility = w >= 1040 ? Visibility.Visible : Visibility.Collapsed;
        SettingsButton.ToolTip = w >= 1040 ? "Ajustes de la app" : "Ajustes";
        Wordmark.Visibility = w >= 500 ? Visibility.Visible : Visibility.Collapsed;   // portrait mirroring: the status gets the room
    }

    // ---------- Ctrl+K palette and quick bar ----------

    public static readonly RoutedUICommand OpenPaletteCommand = new("Buscar funciones", "OpenPalette", typeof(MainWindow));

    private void SetUpCommands()
    {
        QuickBar.WindowInfo = () => new PcWindowState(_mirroring, _recording, _fullscreen, Topmost,
                                                      _recording ? FormatTime((DateTime.UtcNow - _recordingSince).TotalSeconds) : "");
        QuickBar.Execute = RunCommandAsync;
        QuickBar.AddRequested += OpenPalette;
        QuickBar.SetIds(_settings.PcQuickBar);
        Palette.Execute = RunCommandAsync;
        Palette.Pinned = () => _settings.PcQuickBar;
        Palette.TogglePin = TogglePin;
        // keyboard shortcuts (Ctrl+K, Ctrl+S...) need a focused element: on a fresh window nothing has the focus yet
        // (deferred: WPF first restores the element that had the focus when the window was left)
        Activated += (_, _) => Dispatcher.BeginInvoke(() => { if (IsActive && !IsKeyboardFocusWithin) Focus(); },
                                                      System.Windows.Threading.DispatcherPriority.Input);
        // the palette is drawn for the current window bounds: close it if they change
        LocationChanged += (_, _) => Palette.Close();
        SizeChanged += (_, _) => Palette.Close();
    }

    private void OpenPalette_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        if (Palette.IsOpen) Palette.Close();
        else OpenPalette();
    }

    private void OpenPalette()
    {
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        HideToolbar();   // the palette goes over the video: the floating bar would sit on top of it
        // under the quick bar when it shows, so pinning / unpinning is seen there at once
        double top = CommandBar.IsVisible ? CommandBar.TranslatePoint(new Point(0, CommandBar.ActualHeight), RootGrid).Y + 12 : double.NaN;
        Palette.Open(RootGrid, top);
    }

    /// <summary>Pins / unpins a quick bar command and saves it. Returns null when done, or why not.</summary>
    private string? TogglePin(string id)
    {
        var ids = _settings.PcQuickBar.ToList();
        if (ids.Remove(id))
        {
            if (ids.Count == 0) return "La barra necesita al menos un acceso";
        }
        else
        {
            if (ids.Count >= QuickBarIds.Max) return $"La barra admite {QuickBarIds.Max} accesos: quita uno antes";
            ids.Add(id);
        }
        _settings.PcQuickBar = ids;
        QuickBar.SetIds(ids);
        try { _settings.Save(); }
        catch (Exception ex) { AppLog.Write("save quick bar failed: " + ex.Message); return "No se pudo guardar la barra"; }
        return null;
    }

    /// <summary>Runs a PC command from the palette or the quick bar, reusing the window's own actions.</summary>
    private async Task RunCommandAsync(string id)
    {
        try
        {
            switch (id)
            {
                case "sound" or "mic" or "awake" or "clip" or "lock":
                    ReportQuick(id, await QuickState.RunAsync(id));
                    break;
                case "screenshot":
                    if (Video.Visibility == Visibility.Visible) { TakeScreenshot(); break; }
                    var shot = await QuickState.RunAsync("screenshot");
                    if (shot.Ok)
                    {
                        LogActivity("\uE722", "Captura guardada", shot.Message ?? "");
                        SetStatus("Captura guardada en Imágenes\\AirPlayWin", "#22C55E");
                    }
                    else SetStatus("No se pudo guardar la captura", "#EF4444");
                    break;
                case "record":
                    if (_recording || _canRecord) ToggleRecording();
                    else SetStatus("Se graba lo que se duplica: empieza a duplicar la pantalla del iPhone", "#F59E0B");
                    break;
                case "fullscreen":
                    if (_mirroring) ToggleFullscreen();
                    else SetStatus("La pantalla completa es para el vídeo: empieza a duplicar la pantalla", "#F59E0B");
                    break;
                case "topmost":
                    ToggleTopmost();
                    SetStatus(Topmost ? "La ventana se mantiene encima" : "La ventana ya no se mantiene encima", "#22C55E");
                    break;
                case "clip-settings":
                    AppLinks.Open(PcClip.SettingsUri);
                    break;
                case "settings":
                    OpenSettings();
                    break;
                case "share-folder":
                    if (_share is null) SetStatus("Compartir archivos está desactivado", "#F59E0B");
                    else OpenShareFolder_Click(this, new RoutedEventArgs());
                    break;
                case "help":
                    AppLinks.Open(AppLinks.Help);
                    break;
                case "update":
                    SetStatus("Buscando actualizaciones…", "#22C55E");
                    string msg = await CheckForUpdatesAsync(manual: true);
                    if (msg.Length > 0) SetStatus(msg, "#22C55E");
                    break;
                default:
                    AppLog.Write($"unknown command '{id}'");
                    break;
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"command '{id}' failed: {ex}");
            SetStatus("No se pudo completar la acción", "#EF4444");
        }
        QuickBar.Refresh();
    }

    private void ReportQuick(string id, QuickResult r)
    {
        var st = r.State;
        switch (id)
        {
            case "sound" when r.Ok:
                LogActivity(st.SoundMuted ? "\uE74F" : "\uE767", st.SoundMuted ? "Sonido del PC silenciado" : "Sonido del PC activado");
                SetStatus(st.SoundMuted ? "Sonido del PC silenciado" : "Sonido del PC activado", "#22C55E");
                break;
            case "mic" when r.Ok:
                LogActivity(st.MicMuted ? "\uEC54" : "\uE720", st.MicMuted ? "Micrófono silenciado" : "Micrófono activado");
                SetStatus(st.MicMuted ? "Micrófono silenciado" : "Micrófono activado", "#22C55E");
                break;
            case "mic" when r.Message == "no-mic":
                SetStatus("No hay ningún micrófono conectado", "#F59E0B");
                break;
            case "awake" when r.Ok:
                SetStatus(st.Awake ? "El PC no se suspenderá" : "El PC vuelve a suspenderse como siempre", "#22C55E");
                break;
            case "clip" when r.Ok:
                SetStatus("Guardando los últimos 30 segundos (Win+Alt+G)", "#22C55E");
                break;
            case "clip" when r.Message == "needs-setup":
                SetStatus("Activa la grabación en segundo plano de la Xbox Game Bar («Ajustes de captura»)", "#F59E0B");
                break;
            default:
                if (!r.Ok) SetStatus("No se pudo completar la acción", "#EF4444");
                break;
        }
    }

    // ---------- media keys / Windows media flyout ----------

    private async void OnMediaKey(MediaControls.Button b)
    {
        if (_remote is null) return;
        bool ok = b switch
        {
            MediaControls.Button.PlayPause => await _remote.PlayPauseAsync(),
            MediaControls.Button.Next => await _remote.NextAsync(),
            _ => await _remote.PreviousAsync(),
        };
        if (!ok) RemoteFailed();
    }

    // ---------- recording / screenshots / always on top ----------

    private void RecordButton_Click(object sender, RoutedEventArgs e) => ToggleRecording();

    private void ToggleRecording()
    {
        if (_recording) { _receiver.StopRecording(); return; }
        Directory.CreateDirectory(AppSettings.RecordingsFolder);
        string pathBase = Path.Combine(AppSettings.RecordingsFolder, $"AirPlay {DateTime.Now:yyyy-MM-dd HH.mm.ss}");
        int rc = _receiver.StartRecording(pathBase);
        AppLog.Write($"record start '{pathBase}' -> {rc}");
        if (rc == -2) SetStatus("No hay nada que grabar: empieza a duplicar la pantalla", "#F59E0B");
        else if (rc != 0) SetStatus($"No se pudo iniciar la grabación ({rc})", "#EF4444");
    }

    private void OnRecordingChanged(bool on, string pathBase)
    {
        _recording = on;
        QuickBar.Refresh();
        RefreshToolbar();
        RecordButton.Visibility = on ? Visibility.Visible : Visibility.Collapsed;   // the title bar keeps showing it while it lasts
        if (on)
        {
            _recordingBase = pathBase;
            _recordingSince = DateTime.UtcNow;
            RecordTime.Text = "REC 0:00";
            _recordTimer.Start();
            LogActivity("\uE7C8", "Grabando", "La pantalla del iPhone", FeedTone.Alert);
            SetStatus(_recordingStatusText, "#EF4444");
            return;
        }
        _recordTimer.Stop();
        string? file = FindRecording(pathBase);
        if (file is not null)
        {
            LogActivity("\uE7C8", "Grabación guardada", Path.GetFileName(file));
            SetStatus("Grabación guardada en Vídeos\\AirPlayWin", "#22C55E");
            ((App)Application.Current).NotifySaved("Grabación guardada", Path.GetFileName(file), AppSettings.RecordingsFolder);
        }
    }

    private static string? FindRecording(string pathBase)
    {
        try
        {
            string dir = Path.GetDirectoryName(pathBase)!, prefix = Path.GetFileName(pathBase);
            return new DirectoryInfo(dir).EnumerateFiles(prefix + "*.mp4").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName;
        }
        catch (IOException) { return null; }
    }

    private void TakeScreenshot()
    {
        if (Video.Visibility != Visibility.Visible) return;
        try
        {
            // copy the video area from the screen (works for the GPU-rendered child window)
            var dpi = VisualTreeHelper.GetDpi(Video);
            Point tl = Video.PointToScreen(new Point(0, 0));
            int w = (int)(Video.ActualWidth * dpi.DpiScaleX), h = (int)(Video.ActualHeight * dpi.DpiScaleY);
            using var bmp = new System.Drawing.Bitmap(w, h);
            using (ExcludeToolbarFromCapture())
            using (var g = System.Drawing.Graphics.FromImage(bmp))
                g.CopyFromScreen((int)tl.X, (int)tl.Y, 0, 0, new System.Drawing.Size(w, h));
            Directory.CreateDirectory(AppSettings.ScreenshotsFolder);
            string file = Path.Combine(AppSettings.ScreenshotsFolder, $"AirPlay {DateTime.Now:yyyy-MM-dd HH.mm.ss}.png");
            bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            LogActivity("\uE722", "Captura guardada", Path.GetFileName(file));
            SetStatus("Captura guardada en Imágenes\\AirPlayWin", "#22C55E");
        }
        catch (Exception ex)
        {
            AppLog.Write("screenshot failed: " + ex);
            SetStatus("No se pudo guardar la captura", "#EF4444");
        }
    }

    private void ToggleTopmost()
    {
        Topmost = !Topmost;
        RefreshToolbar();   // its state shows on the floating bar (and the quick bar)
    }

    /// <summary>Mirroring can be recorded; an AirPlay video (HLS) can't. The tools themselves are on the floating bar.</summary>
    private bool _canRecord;

    private void SetMirrorTools(bool visible, bool canRecord)
    {
        _canRecord = visible && canRecord;
        RefreshToolbar();
    }

    /// <summary>Shapes the window like the iPhone screen (portrait / landscape) while mirroring.</summary>
    private void FitWindowTo(double contentW, double contentH)
    {
        if (!_settings.AutoFitWindow || WindowState != WindowState.Normal || _fullscreen || contentW <= 0 || contentH <= 0) return;
        _preFitBounds ??= new Rect(Left, Top, Width, Height);
        double videoH = Math.Max(300, ActualHeight - TopBar.ActualHeight);
        double targetW = Math.Round(videoH * contentW / contentH);
        var work = SystemParameters.WorkArea;
        double room = work.Width - (Settings.IsOpen ? Settings.Width : 0);
        if (targetW > room) { targetW = room; videoH = targetW * contentH / contentW; }
        MinWidth = 320;
        double cx = Left + Width / 2;
        // the settings panel already has its column next to the video: keep it (else LayOutSettings adds it later)
        double panel = SettingsSpace.Width.Value;
        if (panel > 0) { _widenedForSettings = panel; _shiftedForSettings = 0; }
        Width = targetW + panel;
        Height = videoH + TopBar.ActualHeight;
        Left = Math.Clamp(cx - Width / 2, work.Left, work.Right - Width);
        Top = Math.Clamp(Top, work.Top, work.Bottom - Height);
    }

    private void RestoreWindowFit()
    {
        MinWidth = 920;
        if (_preFitBounds is not { } r || WindowState != WindowState.Normal) { _preFitBounds = null; return; }
        Left = r.X; Top = r.Y; Width = r.Width; Height = r.Height;
        _preFitBounds = null;
        _widenedForSettings = _shiftedForSettings = 0;   // the pre-fit bounds are the size without the video and its settings column
    }

    // ---------- floating bar over the video ----------
    // Review focus 1 (airspace): nothing WPF can be drawn over the native video HWND, so the bar is its own borderless
    // window owned by this one (Controls/MirrorToolbar), placed in physical pixels over the bottom of the video only (never
    // over the settings column) and moved again whenever the window moves, resizes, changes DPI or goes full screen.
    // The video HWND swallows the mouse, so a cheap poll of the cursor runs only while the video shows: a move over the
    // video shows the bar, 3 s without use hide it (not while it has the keyboard or the pointer). F6 gives it the keyboard.

    private Controls.MirrorToolbar? _toolbar;
    private readonly Controls.ToolbarAutoHide _toolbarIdle = new(TimeSpan.FromSeconds(3));
    // Input priority: at the default (Background) other UI work can hold a tick back for most of a second
    private readonly System.Windows.Threading.DispatcherTimer _toolbarPoll = new(System.Windows.Threading.DispatcherPriority.Input)
        { Interval = TimeSpan.FromMilliseconds(120) };
    private NativeWin.POINT _lastCursor;

    private void SetUpMirrorToolbar()
    {
        _toolbarPoll.Tick += (_, _) => ToolbarTick();
        LocationChanged += (_, _) => PlaceToolbar();
        DpiChanged += (_, _) => PlaceToolbar();
        Video.SizeChanged += (_, _) => PlaceToolbar();   // also when the settings column opens next to the video
        IsVisibleChanged += (_, _) => UpdateToolbarAvailability();   // to the tray: the bar goes too
        Closed += (_, _) => { _toolbarPoll.Stop(); _toolbar?.Close(); _toolbar = null; };
    }

    /// <summary>The video shows in a visible, not minimized window: watch the pointer; otherwise hide the bar.</summary>
    private void UpdateToolbarAvailability()
    {
        if (Video.Visibility == Visibility.Visible && IsVisible && WindowState != WindowState.Minimized)
        {
            if (_toolbarPoll.IsEnabled) return;
            NativeWin.GetCursorPos(out _lastCursor);   // only a real move from here on shows the bar
            _toolbarPoll.Start();
        }
        else
        {
            _toolbarPoll.Stop();
            HideToolbar();
        }
    }

    /// <summary>Not over the palette, nor while a message box has disabled the window.</summary>
    private bool ToolbarBlocked => Palette.IsOpen || !NativeWin.IsWindowEnabled(new WindowInteropHelper(this).Handle);

    private Controls.MirrorToolbar EnsureToolbar()
    {
        if (_toolbar is not null) return _toolbar;
        var t = new Controls.MirrorToolbar { Owner = this };
        // the window's own handlers: the bar only asks
        t.ScreenshotRequested += TakeScreenshot;
        t.RecordRequested += () => { if (_recording || _canRecord) ToggleRecording(); };
        t.TopmostRequested += ToggleTopmost;
        t.FullscreenRequested += () =>
        {
            if (!_mirroring) return;
            bool keyboard = t.HasKeyboard;
            ToggleFullscreen();   // the state change activates this window: give the keyboard back to the bar
            if (keyboard) Dispatcher.BeginInvoke(() => { if (t.IsVisible) t.FocusFullscreenButton(); },
                                                 System.Windows.Threading.DispatcherPriority.Input);
        };
        t.Used += () => _toolbarIdle.Poke(DateTime.UtcNow);
        t.LeaveRequested += hide =>
        {
            if (hide) HideToolbar();
            Activate();
            if (!IsKeyboardFocusWithin) Focus();
        };
        t.SizeChanged += (_, _) => PlaceToolbar();   // recording time shown / hidden, or its own DPI changed
        t.PaletteRequested += () =>
        {
            HideToolbar();
            Activate();
            OpenPalette();
        };
        // safety net: a closed window can't be shown again, so a new one is made next time
        t.Closed += (_, _) => { if (_toolbar == t) _toolbar = null; };
        _toolbar = t;
        RefreshToolbar();
        return t;
    }

    private void RefreshToolbar()
    {
        if (_toolbar is null) return;
        _toolbar.SetState(new Controls.MirrorToolbarState(
            CanRecord: _recording || _canRecord,
            Recording: _recording,
            RecordTime: _recording ? FormatTime((DateTime.UtcNow - _recordingSince).TotalSeconds) : "",
            Topmost: Topmost,
            Fullscreen: _fullscreen));
        // above its owner when that is on top; in full screen too: once the bar has the keyboard (F6) the foreground window
        // is no longer full screen, so the taskbar comes back over the video and would cover the bar
        bool top = Topmost || _fullscreen;
        if (_toolbar.Topmost != top) _toolbar.Topmost = top;
    }

    private void ShowToolbar()
    {
        if (Video.Visibility != Visibility.Visible || !IsVisible || WindowState == WindowState.Minimized || ToolbarBlocked) return;
        var t = EnsureToolbar();
        _toolbarIdle.Poke(DateTime.UtcNow);
        if (t.IsVisible) return;
        RefreshToolbar();
        _ = t.Handle;       // created and measured, so it can be placed before it appears
        PlaceToolbar(force: true);
        t.Show();
        PlaceToolbar();
    }

    /// <summary>Mirroring / a video just started: show the bar for a moment so it's discovered (after the window is fitted).</summary>
    private void ShowToolbarOnce() =>
        Dispatcher.BeginInvoke(ShowToolbar, System.Windows.Threading.DispatcherPriority.Loaded);

    private void HideToolbar()
    {
        // Visibility, not IsVisible: when this window is minimized Windows has already hidden the bar (IsVisible false) and
        // would show it again on restore unless it is hidden for real
        if (_toolbar is not { Visibility: Visibility.Visible } t) return;
        bool hadKeyboard = t.IsActive;
        t.Hide();
        if (hadKeyboard && IsVisible) Activate();   // the keyboard comes back here, not to whatever window is behind
    }

    /// <summary>F6: show the bar and give it the keyboard.</summary>
    private void FocusToolbar()
    {
        ShowToolbar();
        if (_toolbar is { IsVisible: true } t) t.FocusFirst();
    }

    /// <summary>Over the bottom of the video (the WPF layout, in physical pixels: current even mid-resize).</summary>
    private void PlaceToolbar(bool force = false)
    {
        if (_toolbar is not { } t || (!t.IsVisible && !force)) return;
        if (Video.Visibility != Visibility.Visible || Video.ActualWidth <= 0 || PresentationSource.FromVisual(Video) is null) return;
        Point tl = Video.PointToScreen(new Point(0, 0));
        Point br = Video.PointToScreen(new Point(Video.ActualWidth, Video.ActualHeight));
        double scale = VisualTreeHelper.GetDpi(Video).DpiScaleX;
        // the bar's size at the video's scale: if the bar is still on another monitor it gets there and rescales itself
        // (WM_DPICHANGED), and its SizeChanged places it again
        double w = t.ActualWidth > 0 ? t.ActualWidth : t.DesiredSize.Width, h = t.ActualHeight > 0 ? t.ActualHeight : t.DesiredSize.Height;
        if (w <= 0 || h <= 0) return;
        var video = new Controls.PixelRect((int)Math.Round(tl.X), (int)Math.Round(tl.Y), (int)Math.Round(br.X), (int)Math.Round(br.Y));
        var screen = video;   // the monitor (full screen) or its work area: the part of the video that is really seen
        IntPtr mon = NativeWin.MonitorFromWindow(new WindowInteropHelper(this).Handle, NativeWin.MONITOR_DEFAULTTONEAREST);
        var info = new NativeWin.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeWin.MONITORINFO>() };
        if (NativeWin.GetMonitorInfo(mon, ref info))
        {
            var m = _fullscreen ? info.rcMonitor : info.rcWork;
            screen = new Controls.PixelRect(m.Left, m.Top, m.Right, m.Bottom);
        }
        var (x, y) = Controls.MirrorToolbarPlacement.Place(video, screen, Controls.MirrorToolbarPlacement.ToPixels(w, scale),
                                                            Controls.MirrorToolbarPlacement.ToPixels(h, scale), scale);
        IntPtr hwnd = t.Handle;
        if (NativeWin.GetWindowRect(hwnd, out var r) && r.Left == x && r.Top == y) return;
        NativeWin.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, NativeWin.SWP_NOSIZE | NativeWin.SWP_NOZORDER | NativeWin.SWP_NOACTIVATE);
    }

    private void ToolbarTick()
    {
        if (Video.Visibility != Visibility.Visible || !IsVisible || WindowState == WindowState.Minimized) { UpdateToolbarAvailability(); return; }
        if (ToolbarBlocked) { HideToolbar(); return; }
        NativeWin.GetCursorPos(out var p);
        bool moved = p.X != _lastCursor.X || p.Y != _lastCursor.Y;
        _lastCursor = p;
        bool shown = _toolbar is { IsVisible: true };
        bool overBar = shown && NativeWin.GetWindowRect(_toolbar!.Handle, out var r) && new Controls.PixelRect(r.Left, r.Top, r.Right, r.Bottom).Contains(p.X, p.Y);
        if (moved && !overBar && PointerOnVideo(p)) { ShowToolbar(); return; }
        if (!shown) return;
        PlaceToolbar();   // catches anything the events missed (e.g. a monitor's scale changed under the window)
        if (_toolbarIdle.ShouldHide(DateTime.UtcNow, focused: _toolbar!.HasKeyboard, hovered: overBar)) HideToolbar();
    }

    /// <summary>The pointer is on the video and no other window is in front of it there. The hit window is this one, the
    /// video HWND or a child of it (the sink may draw into its own child window); a plain STATIC answers HTTRANSPARENT,
    /// so the hit test usually lands on this window itself, hence the rectangle check.</summary>
    private bool PointerOnVideo(NativeWin.POINT p)
    {
        IntPtr video = Video.VideoHandle;
        if (video == IntPtr.Zero || !NativeWin.GetWindowRect(video, out var r) || !new Controls.PixelRect(r.Left, r.Top, r.Right, r.Bottom).Contains(p.X, p.Y))
            return false;
        return NativeWin.GetAncestor(NativeWin.WindowFromPoint(p), NativeWin.GA_ROOT) == new WindowInteropHelper(this).Handle;
    }

    /// <summary>While a screenshot of the video is copied from the screen, the bar on top of it is left out (it stays on
    /// screen and keeps the keyboard). WDA_EXCLUDEFROMCAPTURE needs Windows 10 2004 (build 19041); before that it acts like
    /// WDA_MONITOR and would paint the bar black in the picture, so older builds skip it and the bar is captured.</summary>
    private IDisposable? ExcludeToolbarFromCapture()
    {
        if (_toolbar is not { IsVisible: true } t || Environment.OSVersion.Version.Build < 19041) return null;
        IntPtr h = t.Handle;
        if (!NativeWin.SetWindowDisplayAffinity(h, NativeWin.WDA_EXCLUDEFROMCAPTURE)) return null;
        NativeWin.DwmFlush();   // let the compositor draw a frame without it
        return new Restore(() => NativeWin.SetWindowDisplayAffinity(h, NativeWin.WDA_NONE));
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }

    // ---------- PIN ----------

    private void ShowPin(string pin)
    {
        PinText.Text = pin;
        PinOverlay.Visibility = Visibility.Visible;
        BringToFront();
        LogActivity("\uE72E", "PIN solicitado", pin, FeedTone.Alert);
        _pinTimer?.Stop();
        _pinTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(90) };
        _pinTimer.Tick += (_, _) => { _pinTimer!.Stop(); HidePin(); };
        _pinTimer.Start();
    }

    private void HidePin() => PinOverlay.Visibility = Visibility.Collapsed;
    private void HidePin_Click(object sender, RoutedEventArgs e) => HidePin();

    // ---------- AirPlay video (HLS) ----------

    private void OnVideoPlayStarted(string url)
    {
        HidePin();
        _mirroring = true;
        ShowPanel(video: true);
        SetMirrorTools(true, canRecord: false);
        SetStatus($"Reproduciendo vídeo{(_client is null ? "" : " de " + _client.Name)}", "#3B82F6");
        LogActivity("\uE714", "Reproduciendo vídeo", "Calidad completa", FeedTone.Live);
        FitWindowTo(16, 9);
        if (_settings.ShowOnMirror) BringToFront();
        ShowToolbarOnce();
    }

    // ---------- updates ----------

    private UpdateInfo? _update;
    private string? _updateInstaller;          // downloaded + verified installer
    private bool _updateBusy;
    private readonly System.Windows.Threading.DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromHours(6) };

    /// <summary>Checks GitHub; on installed copies downloads + verifies the new installer in the background.
    /// Returns a short status for the settings window.</summary>
    public async Task<string> CheckForUpdatesAsync(bool manual = false)
    {
        if (!_updateTimer.IsEnabled)
        {
            _updateTimer.Tick += async (_, _) => await CheckForUpdatesAsync();
            _updateTimer.Start();
        }
        if ((!_settings.CheckUpdates && !manual) || _updateBusy) return _updateBusy ? "Descargando la actualización…" : "";
        var u = await UpdateChecker.CheckAsync();
        if (u is null) return $"Tienes la última versión ({UpdateChecker.CurrentVersion.ToString(3)}).";
        bool firstSeen = _update?.Version != u.Version;
        _update = u;
        if (firstSeen) LogActivity("\uE896", "Actualización disponible", u.Version, FeedTone.Alert);

        bool canAuto = UpdateChecker.IsInstalledCopy && u.SetupUrl is not null && u.SumsUrl is not null;
        if (!canAuto || !_settings.AutoInstallUpdates)
        {
            ShowUpdateButton($"Versión {u.Version} disponible", canAuto ? "Descargar e instalar" : "Abrir la página de descarga");
            return $"Versión {u.Version} disponible.";
        }
        await DownloadUpdateAsync(u);
        return _updateInstaller is null ? $"Versión {u.Version}: no se pudo descargar." : $"Versión {u.Version} lista para instalar.";
    }

    private async Task DownloadUpdateAsync(UpdateInfo u)
    {
        if (_updateBusy) return;
        _updateBusy = true;
        try
        {
            ShowUpdateButton($"Descargando {u.Version}…", "La actualización se descarga en segundo plano");
            var progress = new Progress<double>(f => UpdateText.Text = $"Descargando {u.Version}… {f:P0}");
            _updateInstaller = await UpdateChecker.DownloadAsync(u, progress);
            ShowUpdateButton($"Actualizar a {u.Version}", "Reinicia AirPlayWin con la nueva versión (también se instala sola al volver a abrir la app)");
            LogActivity("\uE896", $"Versión {u.Version} lista", "Pulsa «Actualizar» o se instalará al reiniciar", FeedTone.Alert);
            ((App)Application.Current).NotifySaved("Actualización lista",
                $"AirPlayWin {u.Version} se instalará al reiniciar la app.", UpdateChecker.DownloadFolder);
        }
        catch (Exception ex)
        {
            AppLog.Write("update download failed: " + ex.Message);
            ShowUpdateButton($"Versión {u.Version} disponible", "No se pudo descargar: abrir la página de descarga");
            _updateInstaller = null;
        }
        finally { _updateBusy = false; }
    }

    private bool _updateShown;

    private void ShowUpdateButton(string text, string tooltip)
    {
        UpdateText.Text = text;
        UpdateButton.ToolTip = tooltip;
        _updateShown = true;
        UpdateButton.Visibility = Video.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void UpdateButton_Click(object sender, RoutedEventArgs e)
    {
        if (_update is null || _updateBusy) return;
        if (_updateInstaller is not null)
        {
            if (_mirroring &&
                MessageBox.Show(this, "Se cerrará la duplicación para actualizar. ¿Continuar?", "AirPlayWin",
                                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            if (UpdateChecker.LaunchInstaller(_updateInstaller))
                ((App)Application.Current).ExitApp();   // the installer relaunches the new version
            else
                SetStatus("Actualización cancelada", "#F59E0B");
            return;
        }
        if (UpdateChecker.IsInstalledCopy && _update.SetupUrl is not null && _update.SumsUrl is not null)
            await DownloadUpdateAsync(_update);
        else
            AppLinks.Open(_update.PageUrl);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Palette.IsOpen) return;   // the palette handles its own keys (Esc closes it, not full screen)
        // Esc closes the settings panel; inside it the panel handles Esc itself (after an open list closes)
        if (e.Key == Key.Escape && Settings.IsOpen && !Settings.IsKeyboardFocusWithin) { CloseSettings(); e.Handled = true; return; }
        if (e.Key == Key.F11 && _mirroring) { ToggleFullscreen(); e.Handled = true; }
        else if (e.Key == Key.F6 && Keyboard.Modifiers == ModifierKeys.None && Video.Visibility == Visibility.Visible) { FocusToolbar(); e.Handled = true; }
        else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control && _mirroring) { TakeScreenshot(); e.Handled = true; }
        else if (e.Key == Key.R && Keyboard.Modifiers == ModifierKeys.Control && (_recording || _canRecord)) { ToggleRecording(); e.Handled = true; }
        else if (e.Key == Key.Escape && _fullscreen) { ToggleFullscreen(); e.Handled = true; }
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
        if (_toolbar is not null) _toolbar.AllowClose = true;   // closing for real: the bar goes with this window
        base.OnClosing(e);
    }

    private void Ui(Action a) => Dispatcher.BeginInvoke(a);
}
