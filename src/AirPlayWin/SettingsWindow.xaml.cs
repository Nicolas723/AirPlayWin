using System.Windows;
using System.Windows.Interop;
using AirPlayWin.Native;
using AirPlayWin.Services;

namespace AirPlayWin;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;

    /// <summary>True when a setting that only applies at receiver start changed.</summary>
    public bool RestartRequired { get; private set; }

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        Scroller.MaxHeight = SystemParameters.WorkArea.Height - 120;   // small screens: scroll instead of overflowing

        StartWithWindows.IsChecked = StartupManager.IsEnabled();
        StartMinimized.IsChecked = settings.StartMinimized;
        CheckUpdates.IsChecked = settings.CheckUpdates;
        AutoInstallUpdates.IsChecked = settings.AutoInstallUpdates;
        UpdateStatus.Text = $"AirPlayWin {UpdateChecker.CurrentVersion.ToString(3)}";
        if (!UpdateChecker.IsInstalledCopy)
        {
            AutoInstallUpdates.IsEnabled = false;
            AutoInstallHint.Text = "No disponible en la versión portable: se avisará para descargarla";
        }
        ShowOnMirror.IsChecked = settings.ShowOnMirror;
        AutoFit.IsChecked = settings.AutoFitWindow;
        RequirePin.IsChecked = settings.RequirePin;
        AllowRemoteControl.IsChecked = settings.AllowRemoteControl;
        VersionText.Text = $"AirPlayWin {UpdateChecker.CurrentVersion.ToString(3)}";
        UpdatePairedInfo();
        UpdateFileDevicesInfo();

        Loaded += async (_, _) =>
        {
            var outputs = await AudioDevices.ListOutputsAsync();
            AudioOutput.ItemsSource = outputs;
            AudioOutput.SelectedItem = outputs.FirstOrDefault(o => o.Id == _settings.AudioDeviceId) ?? outputs[0];
            await RefreshTailscaleAsync();
        };
        SourceInitialized += (_, _) =>
        {
            int on = 1, round = 2;
            var hwnd = new WindowInteropHelper(this).Handle;
            DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));
            DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));
        };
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
        RestartRequired |= _settings.RequirePin;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        string audio = (AudioOutput.SelectedItem as AudioDevice)?.Id ?? "";
        RestartRequired |= _settings.RequirePin != (RequirePin.IsChecked == true);
        if (_settings.AudioDeviceId != audio) AirPlayReceiver.SetAudioDevice(audio);   // live switch

        _settings.StartMinimized = StartMinimized.IsChecked == true;
        _settings.CheckUpdates = CheckUpdates.IsChecked == true;
        _settings.AutoInstallUpdates = AutoInstallUpdates.IsChecked == true;
        _settings.ShowOnMirror = ShowOnMirror.IsChecked == true;
        _settings.AutoFitWindow = AutoFit.IsChecked == true;
        _settings.RequirePin = RequirePin.IsChecked == true;
        _settings.AllowRemoteControl = AllowRemoteControl.IsChecked == true;
        _settings.AudioDeviceId = audio;
        _settings.Save();
        try { StartupManager.Set(StartWithWindows.IsChecked == true); }
        catch (Exception ex) { AppLog.Write("startup registration failed: " + ex.Message); }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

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
        var img = new System.Windows.Controls.Image { Source = QrImage.Make(link, 10), Width = 260, Height = 260, Margin = new Thickness(0, 0, 0, 12) };
        System.Windows.Media.RenderOptions.SetBitmapScalingMode(img, System.Windows.Media.BitmapScalingMode.NearestNeighbor);
        var text = new System.Windows.Controls.TextBlock
        {
            Text = "1. Activa Tailscale en el iPhone.\n2. Escanea este código con la cámara.\n3. En Safari: Compartir → «Añadir a pantalla de inicio».\nEse icono funciona en casa y fuera de casa.",
            TextWrapping = TextWrapping.Wrap, FontSize = 13, Width = 260,
        };
        var dlg = new Window
        {
            Title = "Acceso desde fuera", Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = System.Windows.Media.Brushes.White,
            Content = new System.Windows.Controls.StackPanel { Margin = new Thickness(24), Children = { img, text } },
        };
        dlg.ShowDialog();
    }

    private async void TsHttps_Click(object sender, RoutedEventArgs e)
    {
        if (_ts is null) return;
        TsHttps.IsEnabled = false;
        try
        {
            var (ok, msg) = _ts.HttpsServing ? await Tailscale.DisableHttpsAsync() : await Tailscale.EnableHttpsAsync(SharePort);
            if (!ok)
            {
                // typical: HTTPS certificates not enabled for the tailnet; the CLI prints the admin-console link
                var link = System.Text.RegularExpressions.Regex.Match(msg, @"https://login\.tailscale\.com/\S+").Value;
                if (link.Length > 0 &&
                    MessageBox.Show(this, "Tailscale necesita que actives HTTPS en tu red (una sola vez). ¿Abrir la página para activarlo?",
                                    "AirPlayWin", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                    AppLinks.Open(link);
                else if (link.Length == 0)
                    MessageBox.Show(this, "Tailscale respondió:\n\n" + msg, "AirPlayWin", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            UpdateStatus.Text = Owner is MainWindow main
                ? await main.CheckForUpdatesAsync(manual: true)
                : (await UpdateChecker.CheckAsync()) is { } u ? $"Versión {u.Version} disponible." : "Tienes la última versión.";
        }
        finally { CheckNowButton.IsEnabled = true; }
    }

    private void HelpLink_Click(object sender, RoutedEventArgs e) => AppLinks.Open(AppLinks.Help);

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
