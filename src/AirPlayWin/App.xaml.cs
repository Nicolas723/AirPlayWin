using System.Diagnostics;
using System.Windows;
using AirPlayWin.FileShare;
using AirPlayWin.Native;
using Forms = System.Windows.Forms;

namespace AirPlayWin;

public partial class App : Application
{
    private const string MutexName = "AirPlayWin.SingleInstance";
    private Mutex? _singleInstance;
    private AirPlayReceiver? _receiver;
    private FileShareServer? _share;

    /// <summary>File sharing server (null when disabled); used by the settings window.</summary>
    public FileShareServer? Share => _share;
    private string? _lastReceivedFolder;
    private MainWindow? _window;
    private Forms.NotifyIcon? _tray;
    private bool _trayHintShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Single instance (a restart waits for the previous process to release it).
        _singleInstance = new Mutex(false, MutexName);
        bool acquired;
        try { acquired = _singleInstance.WaitOne(e.Args.Contains("--restarted") ? 8000 : 0); }
        catch (AbandonedMutexException) { acquired = true; }
        if (!acquired)
        {
            MessageBox.Show("AirPlayWin ya se está ejecutando (mira el icono junto al reloj).", "AirPlayWin",
                            MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        AppLog.Init();
        if (!NativeRuntime.Setup(out string error))
        {
            MessageBox.Show(error, "AirPlayWin", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var settings = AppSettings.Load();

        // a verified update was downloaded in a previous session: install it before starting
        if (settings.CheckUpdates && settings.AutoInstallUpdates && Services.UpdateChecker.IsInstalledCopy
            && !e.Args.Contains("--no-update")
            && Services.UpdateChecker.PendingInstaller(out string? pendingVersion) is { } pending)
        {
            AppLog.Write($"installing pending update {pendingVersion} at startup");
            if (Services.UpdateChecker.LaunchInstaller(pending))
            {
                _singleInstance?.ReleaseMutex();
                Shutdown();
                return;
            }
        }
        _receiver = new AirPlayReceiver();
        if (string.IsNullOrEmpty(settings.InstanceId))
        {
            settings.InstanceId = Guid.NewGuid().ToString("N")[..16];
            settings.Save();
        }
        if (settings.FileSharingEnabled)
            _share = new FileShareServer(settings.ResolveShareFolder(), settings.ReceiverName, settings.InstanceId, AppSettings.FileDevicesPath);
        _window = new MainWindow(_receiver, settings, _share);
        CreateTray(settings.ReceiverName);

        if (settings.StartMinimized || e.Args.Contains(Services.StartupManager.AutostartArg))
        {
            // Window must be loaded once so the video HWND exists before the receiver starts.
            _window.WindowState = WindowState.Minimized;
            _window.Show();
            _window.Hide();
            _window.WindowState = WindowState.Normal;
        }
        else
        {
            _window.Show();
        }
    }

    private void CreateTray(string receiverName)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Abrir", null, (_, _) => _window?.BringToFront());
        menu.Items.Add("Ayuda", null, (_, _) => Services.AppLinks.Open(Services.AppLinks.Help));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Salir", null, (_, _) => ExitApp());

        _tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application,
            Text = $"AirPlayWin — {receiverName}",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.DoubleClick += (_, _) => _window?.BringToFront();
        _tray.BalloonTipClicked += (_, _) =>
        {
            if (_lastReceivedFolder is not null)
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_lastReceivedFolder}\"") { UseShellExecute = true });
        };
    }

    public void NotifyHiddenToTray()
    {
        if (_trayHintShown || _tray is null) return;
        _trayHintShown = true;
        _tray.ShowBalloonTip(3000, "AirPlayWin sigue activo",
            "El receptor continúa en segundo plano. Usa el icono de la bandeja para abrirlo o salir.", Forms.ToolTipIcon.Info);
    }

    public void NotifyFileReceived(string name, string size, string folder)
    {
        if (_tray is null) return;
        _lastReceivedFolder = folder;
        _tray.ShowBalloonTip(3000, "Archivo recibido del iPhone", $"{name} ({size})", Forms.ToolTipIcon.Info);
    }

    public void NotifySaved(string title, string text, string folder)
    {
        if (_tray is null) return;
        _lastReceivedFolder = folder;
        _tray.ShowBalloonTip(3000, title, text, Forms.ToolTipIcon.Info);
    }

    private void StopShare()
    {
        try { _share?.DisposeAsync().AsTask().Wait(3000); } catch { }
        _share = null;
    }

    public void ExitApp()
    {
        if (_window is not null) _window.AllowClose = true;
        _receiver?.Stop();
        StopShare();
        _tray?.Dispose();
        _tray = null;
        _window?.Close();
        Shutdown();
    }

    /// <summary>Restart the process (receiver settings can only be applied at start).</summary>
    public void Restart()
    {
        _receiver?.Stop();
        StopShare();
        _tray?.Dispose();
        _tray = null;
        _singleInstance?.ReleaseMutex();
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--restarted") { UseShellExecute = false });
        if (_window is not null) _window.AllowClose = true;
        _window?.Close();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (Services.PcDisplay.Warmth > 0) Services.PcDisplay.SetWarmth(0);   // never leave the screens tinted
        _receiver?.Stop();
        _tray?.Dispose();
        base.OnExit(e);
    }
}
