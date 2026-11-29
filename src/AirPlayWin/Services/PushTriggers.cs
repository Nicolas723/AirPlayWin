namespace AirPlayWin.Services;

/// <summary>
/// Events that become push notifications on the phone: the PC started (with Windows), a browser download
/// finished, a power timer is about to fire, and low battery on laptops. Does nothing while no device is subscribed.
/// </summary>
public sealed class PushTriggers : IDisposable
{
    private static readonly string[] PartialExtensions = [".crdownload", ".part", ".partial", ".download", ".opdownload", ".tmp"];
    private readonly string _pcName;
    private readonly FileSystemWatcher? _downloads;
    private readonly Timer _battery;
    private readonly Dictionary<string, DateTime> _recent = new(StringComparer.OrdinalIgnoreCase);
    private bool _lowBatterySent;

    public PushTriggers(string pcName, bool startedWithWindows)
    {
        _pcName = pcName;
        if (startedWithWindows) Send($"{pcName} está encendido", "AirPlayWin está listo para usarse desde el iPhone.", "startup");

        PcPower.Warning += OnPowerWarning;

        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (Directory.Exists(folder))
        {
            try
            {
                // browsers download to "name.crdownload" / "name.part" and rename it when finished
                _downloads = new FileSystemWatcher(folder) { IncludeSubdirectories = false, EnableRaisingEvents = true };
                _downloads.Renamed += OnRenamed;
            }
            catch (Exception ex) { AppLog.Write("push: downloads watcher failed: " + ex.Message); }
        }

        _battery = new Timer(_ => CheckBattery(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2));
    }

    private void OnPowerWarning(string text) => Send(_pcName, text, "power");

    private void OnRenamed(object sender, RenamedEventArgs e)
    {
        string oldExt = Path.GetExtension(e.OldName ?? "");
        string newExt = Path.GetExtension(e.Name ?? "");
        if (!PartialExtensions.Contains(oldExt, StringComparer.OrdinalIgnoreCase) || PartialExtensions.Contains(newExt, StringComparer.OrdinalIgnoreCase)) return;
        lock (_recent)
        {
            // some browsers rename twice; one notification per file per minute
            if (_recent.TryGetValue(e.Name!, out var at) && DateTime.UtcNow - at < TimeSpan.FromMinutes(1)) return;
            _recent[e.Name!] = DateTime.UtcNow;
        }
        long size = 0;
        try { size = new FileInfo(e.FullPath).Length; } catch (Exception) { }
        Send("Descarga terminada", $"{e.Name}{(size > 0 ? $" · {Size(size)}" : "")} en {_pcName}", "download");
    }

    private void CheckBattery()
    {
        if (PcStatus.Battery() is not { } b) return;
        if (b.Charging || b.Percent > 25) { _lowBatterySent = false; return; }
        if (b.Percent <= 15 && !_lowBatterySent)
        {
            _lowBatterySent = true;
            Send($"Batería baja en {_pcName}", $"Queda un {b.Percent} %. Conecta el cargador.", "battery");
        }
    }

    private static void Send(string title, string body, string tag)
    {
        if (WebPush.Count == 0) return;
        _ = Task.Run(async () =>
        {
            int n = await WebPush.NotifyAsync(title, body, tag: tag);
            AppLog.Write($"push: '{title}' -> {n} device(s)");
        });
    }

    private static string Size(long b) => b < 1 << 20 ? $"{b / 1024} KB" : b < 1L << 30 ? $"{b / 1048576.0:0.#} MB" : $"{b / 1073741824.0:0.##} GB";

    public void Dispose()
    {
        PcPower.Warning -= OnPowerWarning;
        _downloads?.Dispose();
        _battery.Dispose();
    }
}
