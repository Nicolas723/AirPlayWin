using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using AirPlayWin.Native;
using AirPlayWin.Services;

namespace AirPlayWin.Controls;

/// <summary>
/// App settings as a side panel inside the main window (it replaced the separate settings window): same sections and
/// behaviour. Values are loaded on every Open; «Guardar» applies them, «Cancelar», ✕ and Esc discard them. The host
/// places the panel (never over the native video) and asks for a restart when <see cref="CloseRequested"/> says so.
/// </summary>
public partial class SettingsPanel : UserControl
{
    private AppSettings? _settings;
    private bool _restartRequired;
    private bool _closing;

    /// <summary>The panel wants to close. True = settings were saved and some only apply after a restart.</summary>
    public event Action<bool>? CloseRequested;

    /// <summary>«Buscar ahora»: the host's update check (MainWindow.CheckForUpdatesAsync), returns a short status.</summary>
    public Func<Task<string>>? CheckForUpdates { get; set; }

    public SettingsPanel()
    {
        InitializeComponent();
        VersionText.Text = $"AirPlayWin {UpdateChecker.CurrentVersion.ToString(3)}";
        if (!UpdateChecker.IsInstalledCopy)
        {
            AutoInstallUpdates.IsEnabled = false;
            AutoInstallHint.Text = "No disponible en la versión portable: se avisará para descargarla";
        }
    }

    /// <summary>Open (or sliding in): Visible and not on its way out.</summary>
    public bool IsOpen => Visibility == Visibility.Visible && !_closing;

    /// <summary>Loads the current values, slides the panel in and puts the keyboard focus in it. No slide next to the
    /// native video (its column appears at once, and a sliding WPF panel would pass under the video HWND).</summary>
    public void Open(AppSettings settings, bool animate = true)
    {
        _settings = settings;
        _restartRequired = false;
        LoadValues();
        _closing = false;
        Visibility = Visibility.Visible;
        Scroller.ScrollToTop();
        Animate(from: Width, to: 0, animate, done: null);
        Dispatcher.BeginInvoke(FocusFirst, System.Windows.Threading.DispatcherPriority.Input);
        _ = LoadSlowValuesAsync();
    }

    /// <summary>Slides the panel out (the host already handled the result).</summary>
    public void Close(bool animate = true)
    {
        if (!IsOpen) return;
        _closing = true;
        Animate(from: 0, to: Width, animate, done: () =>
        {
            if (_closing) Visibility = Visibility.Collapsed;
            _closing = false;
        });
    }

    public void FocusFirst() => NameBox.Focus();

    private void Animate(double from, double to, bool animate, Action? done)
    {
        // "reduce motion" (Windows animation effects off): no slide
        if (!animate || !SystemParameters.ClientAreaAnimation)
        {
            Slide.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, null);
            Slide.X = to;
            done?.Invoke();
            return;
        }
        var anim = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        if (done is not null) anim.Completed += (_, _) => done();
        Slide.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, anim);
    }

    private void LoadValues()
    {
        var s = _settings!;
        NameBox.Text = s.ReceiverName;
        // a cancelled session's choice must not survive: the list is filled again (async) with the saved device
        AudioOutput.ItemsSource = null;
        AudioOutput.SelectedItem = null;
        StartWithWindows.IsChecked = StartupManager.IsEnabled();
        StartMinimized.IsChecked = s.StartMinimized;
        CheckUpdates.IsChecked = s.CheckUpdates;
        AutoInstallUpdates.IsChecked = s.AutoInstallUpdates;
        UpdateStatus.Text = $"AirPlayWin {UpdateChecker.CurrentVersion.ToString(3)}";
        ShowOnMirror.IsChecked = s.ShowOnMirror;
        AutoFit.IsChecked = s.AutoFitWindow;
        RequirePin.IsChecked = s.RequirePin;
        AllowRemoteControl.IsChecked = s.AllowRemoteControl;
        UpdatePairedInfo();
        UpdateFileDevicesInfo();
    }

    private async Task LoadSlowValuesAsync()
    {
        try
        {
            var outputs = await AudioDevices.ListOutputsAsync();
            AudioOutput.ItemsSource = outputs;
            AudioOutput.SelectedItem = outputs.FirstOrDefault(o => o.Id == _settings!.AudioDeviceId) ?? outputs.FirstOrDefault();
            await RefreshTailscaleAsync();
        }
        catch (Exception ex) { AppLog.Write("settings panel load failed: " + ex.Message); }
    }

    private void Panel_KeyDown(object sender, KeyEventArgs e)
    {
        // bubbling: an open combo box list handles Esc first and closes only itself
        if (e.Key == Key.Escape && IsOpen)
        {
            e.Handled = true;
            CloseRequested?.Invoke(false);
        }
    }

    private void UpdatePairedInfo()
    {
        int n = 0;
        try
        {
            if (File.Exists(AppSettings.PairingRegisterPath))
                n = File.ReadAllLines(AppSettings.PairingRegisterPath).Count(l => l.Trim().Length > 0);
        }
        catch (IOException) { }
        PairedInfo.Text = n == 0 ? "Ninguno" : n == 1 ? "1 dispositivo" : $"{n} dispositivos";
    }

    private void UpdateFileDevicesInfo()
    {
        var tokens = ((App)Application.Current).Share?.Tokens;
        int n = tokens?.Count ?? 0;
        FileDevicesInfo.Text = n == 0 ? "Ningún dispositivo vinculado"
            : (n == 1 ? "1 dispositivo vinculado" : $"{n} dispositivos vinculados") + " · tendrán que volver a vincularse";
    }

    private void ForgetFileDevices_Click(object sender, RoutedEventArgs e)
    {
        ((App)Application.Current).Share?.Tokens.Clear();
        WebPush.Clear();   // revoked devices stop receiving notifications too
        UpdateFileDevicesInfo();
    }

    private void ForgetDevices_Click(object sender, RoutedEventArgs e)
    {
        try { File.Delete(AppSettings.PairingRegisterPath); } catch (IOException) { }
        UpdatePairedInfo();
        _restartRequired |= _settings!.RequirePin;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var s = _settings!;
        string audio = (AudioOutput.SelectedItem as AudioDevice)?.Id ?? s.AudioDeviceId;
        string name = NameBox.Text.Trim();
        _restartRequired |= s.RequirePin != (RequirePin.IsChecked == true);
        _restartRequired |= name.Length > 0 && name != s.ReceiverName;   // the name is announced when the receiver starts
        if (s.AudioDeviceId != audio) AirPlayReceiver.SetAudioDevice(audio);   // live switch

        if (name.Length > 0) s.ReceiverName = name;
        s.StartMinimized = StartMinimized.IsChecked == true;
        s.CheckUpdates = CheckUpdates.IsChecked == true;
        s.AutoInstallUpdates = AutoInstallUpdates.IsChecked == true;
        s.ShowOnMirror = ShowOnMirror.IsChecked == true;
        s.AutoFitWindow = AutoFit.IsChecked == true;
        s.RequirePin = RequirePin.IsChecked == true;
        s.AllowRemoteControl = AllowRemoteControl.IsChecked == true;
        s.AudioDeviceId = audio;
        s.Save();
        try { StartupManager.Set(StartWithWindows.IsChecked == true); }
        catch (Exception ex) { AppLog.Write("startup registration failed: " + ex.Message); }

        CloseRequested?.Invoke(_restartRequired);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(false);

    // ---------- remote access (Tailscale) ----------

    private TailscaleStatus? _ts;
    private static int SharePort => ((App)Application.Current).Share?.Port is int p and > 0 ? p : 8090;

    private async Task RefreshTailscaleAsync()
    {
        TsStatus.Text = "Comprobando…";
        _ts = await Tailscale.GetStatusAsync(SharePort);
        string? url = _ts.BaseUrl(SharePort);
        TsInstall.Visibility = _ts.Installed ? Visibility.Collapsed : Visibility.Visible;
        TsLogin.Visibility = _ts.Installed && !_ts.Running ? Visibility.Visible : Visibility.Collapsed;
        TsQr.Visibility = _ts.Running ? Visibility.Visible : Visibility.Collapsed;
        TsHttps.Visibility = _ts.Running ? Visibility.Visible : Visibility.Collapsed;
        TsHttps.Content = _ts.HttpsServing ? "Desactivar HTTPS" : "Activar HTTPS";
        TsAddress.Visibility = url is null ? Visibility.Collapsed : Visibility.Visible;
        TsAddress.Text = url ?? "";
        TsStatus.Text = !_ts.Installed ? "No está instalado en este PC. «Instalar Tailscale» lo descarga del sitio oficial (unos 40 MB)."
            : _ts.State == "NeedsLogin" ? "Instalado. Falta iniciar sesión con tu cuenta (Google, Microsoft, Apple…)."
            : !_ts.Running ? "Instalado, pero desconectado: inicia sesión o actívalo desde su icono en la bandeja."
            : _ts.HttpsServing ? "Conectado · con HTTPS (necesario para las notificaciones)."
            : "Conectado. Escanea el QR con el iPhone (con Tailscale activo) para usar la app desde cualquier sitio.";
    }

    private async void TsInstall_Click(object sender, RoutedEventArgs e)
    {
        TsInstall.IsEnabled = TsRefresh.IsEnabled = false;
        try
        {
            string? error = await Tailscale.InstallAsync(new Progress<string>(t => TsStatus.Text = t));
            if (error is not null) { TsStatus.Text = error; return; }
            TsStatus.Text = "Tailscale instalado. Abriendo el inicio de sesión…";
            await Task.Delay(1500);   // let the Tailscale service start
            string? loginError = await Tailscale.LoginAsync();
            if (loginError is not null) TsStatus.Text = loginError;
        }
        finally { TsInstall.IsEnabled = TsRefresh.IsEnabled = true; }
        await Task.Delay(1000);
        await RefreshTailscaleAsync();
    }

    private async void TsLogin_Click(object sender, RoutedEventArgs e)
    {
        TsLogin.IsEnabled = false;
        try
        {
            string? error = await Tailscale.LoginAsync();
            TsStatus.Text = error ?? "Inicia sesión en el navegador y luego pulsa «Comprobar».";
        }
        finally { TsLogin.IsEnabled = true; }
    }

    private async void TsRefresh_Click(object sender, RoutedEventArgs e) => await RefreshTailscaleAsync();

    private void TsQr_Click(object sender, RoutedEventArgs e)
    {
        var share = ((App)Application.Current).Share;
        string? url = _ts?.BaseUrl(SharePort);
        if (share is null || url is null) return;
        string link = share.PairUrlFor(url);
        var img = new Image { Source = QrImage.Make(link, 10), Width = 260, Height = 260, Margin = new Thickness(0, 0, 0, 12) };
        System.Windows.Media.RenderOptions.SetBitmapScalingMode(img, System.Windows.Media.BitmapScalingMode.NearestNeighbor);
        var text = new TextBlock
        {
            Text = "1. Activa Tailscale en el iPhone.\n2. Escanea este código con la cámara.\n3. En Safari: Compartir → «Añadir a pantalla de inicio».\nEse icono funciona en casa y fuera de casa.",
            TextWrapping = TextWrapping.Wrap, FontSize = 13, Width = 260,
            Foreground = (System.Windows.Media.Brush)FindResource("Bg"),   // dark text on the white QR sheet
        };
        // a separate window (not WPF content of this one), so it is never hidden behind the native video
        var dlg = new Window
        {
            Title = "Acceso desde fuera", Owner = Window.GetWindow(this), SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (System.Windows.Media.Brush)FindResource("Fg"),
            Content = new StackPanel { Margin = new Thickness(24), Children = { img, text } },
        };
        dlg.ShowDialog();
    }

    private async void TsHttps_Click(object sender, RoutedEventArgs e)
    {
        if (_ts is null) return;
        TsHttps.IsEnabled = false;
        var owner = Window.GetWindow(this);
        try
        {
            var (ok, msg) = _ts.HttpsServing ? await Tailscale.DisableHttpsAsync() : await Tailscale.EnableHttpsAsync(SharePort);
            if (!ok)
            {
                // typical: HTTPS certificates not enabled for the tailnet; the CLI prints the admin-console link
                var link = System.Text.RegularExpressions.Regex.Match(msg, @"https://login\.tailscale\.com/\S+").Value;
                if (link.Length > 0 &&
                    MessageBox.Show(owner, "Tailscale necesita que actives HTTPS en tu red (una sola vez). ¿Abrir la página para activarlo?",
                                    "AirPlayWin", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                    AppLinks.Open(link);
                else if (link.Length == 0)
                    MessageBox.Show(owner, "Tailscale respondió:\n\n" + msg, "AirPlayWin", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally { TsHttps.IsEnabled = true; }
        await RefreshTailscaleAsync();
    }

    private async void CheckNow_Click(object sender, RoutedEventArgs e)
    {
        CheckNowButton.IsEnabled = false;
        UpdateStatus.Text = "Buscando…";
        try
        {
            UpdateStatus.Text = CheckForUpdates is not null
                ? await CheckForUpdates()
                : (await UpdateChecker.CheckAsync()) is { } u ? $"Versión {u.Version} disponible." : "Tienes la última versión.";
        }
        finally { CheckNowButton.IsEnabled = true; }
    }

    private void HelpLink_Click(object sender, RoutedEventArgs e) => AppLinks.Open(AppLinks.Help);
}
