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
