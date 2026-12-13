using Microsoft.Win32;

namespace AirPlayWin.Services;

public enum ClipAvailability { Ready, NeedsSetup }

/// <summary>What happened when a clip was asked for: Sent only means Win+Alt+G was pressed; the Game Bar may still
/// not record (the desktop or Explorer, background recording off on battery...). ClipSaved tells when a clip appears.</summary>
public enum ClipRequest { Sent, NeedsSetup, KeysFailed }

public record CaptureFile(string Path, string Name, long Size, DateTime Modified, bool IsVideo);

/// <summary>Clip de los últimos 30 s con la Xbox Game Bar (Win+Alt+G) y lista de últimas capturas.</summary>
public static class PcClip
{
    public const string SettingsUri = "ms-settings:gaming-gamedvr";
    const string GameDvrKey = @"Software\Microsoft\Windows\CurrentVersion\GameDVR";
    static readonly string[] VideoExt = [".mp4", ".mkv", ".avi", ".mov", ".webm"];
    static readonly string[] ImageExt = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp"];

    public static ClipAvailability Evaluate(int? appCaptureEnabled, int? historicalCaptureEnabled) =>
        appCaptureEnabled == 1 && historicalCaptureEnabled == 1 ? ClipAvailability.Ready : ClipAvailability.NeedsSetup;

    public static ClipAvailability GetAvailability()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(GameDvrKey);
            return Evaluate(k?.GetValue("AppCaptureEnabled") as int?, k?.GetValue("HistoricalCaptureEnabled") as int?);
        }
        catch (Exception ex) { AppLog.Write("PcClip.GetAvailability: " + ex.Message); return ClipAvailability.NeedsSetup; }
    }

    /// <summary>Si la Game Bar está lista pulsa Win+Alt+G; si no, no hace nada y devuelve NeedsSetup.</summary>
    public static ClipRequest SaveClip() => SaveClip(GetAvailability, PcInput.PressCombo);

    public static ClipRequest SaveClip(Func<ClipAvailability> availability, Func<string, bool> pressCombo)
    {
        if (availability() != ClipAvailability.Ready) return ClipRequest.NeedsSetup;
        if (pressCombo("win+alt+g")) return ClipRequest.Sent;
        AppLog.Write("PcClip.SaveClip: no se pudo pulsar win+alt+g");
        return ClipRequest.KeysFailed;
    }

    public static string CapturesFolder
    {
        get
        {
            var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            var captures = Path.Combine(videos, "Captures");
            return Directory.Exists(captures) ? captures : videos;
        }
    }

    public static IReadOnlyList<CaptureFile> Latest(int count) =>
        Latest(count, [CapturesFolder, AppSettings.ScreenshotsFolder]);

    public static IReadOnlyList<CaptureFile> Latest(int count, IEnumerable<string> folders)
    {
        var result = new List<CaptureFile>();
        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (!Directory.Exists(folder)) continue;
                foreach (var f in new DirectoryInfo(folder).EnumerateFiles())
                {
                    var ext = f.Extension.ToLowerInvariant();
                    bool video = VideoExt.Contains(ext);
                    if (!video && !ImageExt.Contains(ext)) continue;
                    result.Add(new CaptureFile(f.FullName, f.Name, f.Length, f.LastWriteTime, video));
                }
            }
            catch (Exception ex) { AppLog.Write("PcClip.Latest: " + ex.Message); }
        }
        return result.OrderByDescending(c => c.Modified).Take(Math.Max(0, count)).ToList();
    }

    // --- Aviso de clip guardado -------------------------------------------------
    static Action<CaptureFile>? _clipSaved;
    static IDisposable? _watcher;
    static readonly object Gate = new();

    /// <summary>Se dispara cuando un .mp4 nuevo de CapturesFolder está completo. Vigilancia perezosa: empieza al suscribirse o con StartWatching().</summary>
    public static event Action<CaptureFile>? ClipSaved
    {
        add { lock (Gate) _clipSaved += value; StartWatching(); }
        remove { lock (Gate) _clipSaved -= value; }
    }

    public static void StartWatching()
    {
        lock (Gate)
        {
            if (_watcher != null) return;
            try
            {
                var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                _watcher = Watch(videos, c =>
                {
                    Action<CaptureFile>? handlers;
                    lock (Gate) handlers = _clipSaved;
                    Dispatch(handlers, c);
                });
            }
            catch (Exception ex) { AppLog.Write("PcClip.StartWatching: " + ex.Message); }
        }
    }

    /// <summary>Vigila videosRoot\Captures por .mp4 nuevos. Si Captures aún no existe, vigila videosRoot (solo carpetas, sin recursión) hasta que aparezca y entonces cambia. No crea carpetas.</summary>
    public static IDisposable Watch(string videosRoot, Action<CaptureFile> onClip) => new ClipWatcher(videosRoot, onClip);

    sealed class ClipWatcher : IDisposable
    {
        readonly string _captures;
        readonly Action<CaptureFile> _onClip;
        readonly object _lock = new();
        FileSystemWatcher? _dirWatcher, _fileWatcher;
        bool _disposed;

        public ClipWatcher(string videosRoot, Action<CaptureFile> onClip)
        {
            _captures = Path.Combine(videosRoot, "Captures");
            _onClip = onClip;
            lock (_lock)
            {
                if (Directory.Exists(_captures)) { WatchFiles(); return; }
                if (!Directory.Exists(videosRoot)) return;
                var d = new FileSystemWatcher(videosRoot) { NotifyFilter = NotifyFilters.DirectoryName, IncludeSubdirectories = false };
                d.Created += (_, e) =>
                {
                    if (!string.Equals(e.Name, "Captures", StringComparison.OrdinalIgnoreCase)) return;
                    lock (_lock)
                    {
                        if (_disposed || _fileWatcher != null) return;
                        WatchFiles();
                        _dirWatcher?.Dispose(); _dirWatcher = null;
                    }
                };
                d.EnableRaisingEvents = true;
                _dirWatcher = d;
                if (Directory.Exists(_captures)) { WatchFiles(); d.Dispose(); _dirWatcher = null; }   // creada entre medias
            }
        }

        void WatchFiles()
        {
            if (_fileWatcher != null) return;
            try
            {
                var w = new FileSystemWatcher(_captures, "*.mp4") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
                w.Created += (_, e) => _ = Task.Run(() => WaitAndRaise(e.FullPath, _onClip));
                w.Error += (_, e) =>
                {
                    AppLog.Write("PcClip watcher error: " + e.GetException().Message);
                    _ = Task.Run(() =>
                    {
                        Thread.Sleep(1000);
                        lock (_lock)
                        {
                            if (_disposed || !ReferenceEquals(_fileWatcher, w)) return;
                            w.Dispose();
                            _fileWatcher = null;
                            WatchFiles();
                        }
                    });
                };
                w.EnableRaisingEvents = true;
                _fileWatcher = w;
            }
            catch (Exception ex) { AppLog.Write("PcClip.WatchFiles: " + ex.Message); }
        }

        public void Dispose()
        {
            lock (_lock) { _disposed = true; _dirWatcher?.Dispose(); _fileWatcher?.Dispose(); _dirWatcher = _fileWatcher = null; }
        }
    }

    static void WaitAndRaise(string path, Action<CaptureFile> raise)
    {
        try
        {
            long lastSize = -1;
            var deadline = DateTime.UtcNow.AddSeconds(60);
            while (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(1000);
                if (!File.Exists(path)) return;
                long size = new FileInfo(path).Length;
                bool stable = size > 0 && size == lastSize;
                lastSize = size;
                if (!stable) continue;
                try { using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, System.IO.FileShare.None); }
                catch (IOException) { continue; }
                var fi = new FileInfo(path);
                Dispatch(raise, new CaptureFile(fi.FullName, fi.Name, fi.Length, fi.LastWriteTime, true));
                return;
            }
            AppLog.Write("PcClip.WaitAndRaise: se descartó un clip que no quedó completo en 60 s: " + path);
        }
        catch (Exception ex) { AppLog.Write("PcClip.WaitAndRaise: " + ex.Message); }
    }

    static void Dispatch(Action<CaptureFile>? handlers, CaptureFile capture)
    {
        if (handlers is null) return;
        foreach (Action<CaptureFile> handler in handlers.GetInvocationList())
        {
            try { handler(capture); }
            catch (Exception ex) { AppLog.Write("PcClip.ClipSaved subscriber: " + ex.Message); }
        }
    }
}
