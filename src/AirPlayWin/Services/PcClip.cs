using Microsoft.Win32;

namespace AirPlayWin.Services;

public enum ClipAvailability { Ready, NeedsSetup }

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
    public static ClipAvailability SaveClip()
    {
        var a = GetAvailability();
        if (a != ClipAvailability.Ready) return a;
        if (!PcInput.PressCombo("win+alt+g")) AppLog.Write("PcClip.SaveClip: no se pudo pulsar win+alt+g");
        return a;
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
    static FileSystemWatcher? _watcher;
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
                var folder = CapturesFolder;
                if (!Directory.Exists(folder)) return;
                var w = new FileSystemWatcher(folder, "*.mp4") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
                w.Created += (_, e) => _ = Task.Run(() => WaitAndRaise(e.FullPath));
                w.EnableRaisingEvents = true;
                _watcher = w;
            }
            catch (Exception ex) { AppLog.Write("PcClip.StartWatching: " + ex.Message); }
        }
    }

    static void WaitAndRaise(string path)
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
                Action<CaptureFile>? h; lock (Gate) h = _clipSaved;
                h?.Invoke(new CaptureFile(fi.FullName, fi.Name, fi.Length, fi.LastWriteTime, true));
                return;
            }
        }
        catch (Exception ex) { AppLog.Write("PcClip.WaitAndRaise: " + ex.Message); }
    }
}
