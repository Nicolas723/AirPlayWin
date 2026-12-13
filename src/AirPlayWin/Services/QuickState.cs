namespace AirPlayWin.Services;

public sealed record QuickSnapshot(bool SoundMuted, bool MicAvailable, bool MicMuted, bool Awake, ClipAvailability Clip);

public sealed record QuickResult(bool Ok, string? Message, QuickSnapshot State);

/// <summary>State and execution of the one-tap quick actions shown in the web app.</summary>
public static class QuickState
{
    public static readonly IReadOnlySet<string> Ids =
        new HashSet<string> { "sound", "mic", "awake", "clip", "screenshot", "lock" };

    /// <summary>The current state. Never throws: a part that can't be read (e.g. no audio output) gets a default.</summary>
    public static QuickSnapshot Snapshot() =>
        Snapshot(() => PcAudio.GetMaster().Muted, PcAudio.GetMic, () => KeepAwake.IsOn, PcClip.GetAvailability);

    /// <summary>Builds the snapshot reading each part on its own: one that throws doesn't take the others down.</summary>
    public static QuickSnapshot Snapshot(Func<bool> soundMuted, Func<(bool Available, bool Muted)> mic, Func<bool> awake, Func<ClipAvailability> clip)
    {
        bool muted = Read(soundMuted, false, "sound");
        var (micAvailable, micMuted) = Read(mic, (false, false), "mic");
        return new QuickSnapshot(muted, micAvailable, micMuted, Read(awake, false, "awake"), Read(clip, ClipAvailability.NeedsSetup, "clip"));
    }

    private static readonly HashSet<string> _logged = [];
    private static T Read<T>(Func<T> get, T fallback, string what)
    {
        try { return get(); }
        catch (Exception ex)
        {
            // the phone asks every few seconds: log each kind of failure once
            lock (_logged) if (_logged.Add(what + ": " + ex.Message)) AppLog.Write($"quick state '{what}' unavailable: {ex.Message}");
            return fallback;
        }
    }

    public static async Task<QuickResult> RunAsync(string id)
    {
        try
        {
            switch (id)
            {
                case "sound":
                    PcAudio.SetMaster(null, !PcAudio.GetMaster().Muted);
                    return Done(true);
                case "mic":
                    var mic = PcAudio.GetMic();
                    if (!mic.Available) return Done(false, "no-mic");
                    return Done(PcAudio.SetMicMuted(!mic.Muted));
                case "awake":
                    KeepAwake.Toggle();
                    return Done(true);
                case "clip":
                    return PcClip.SaveClip() switch
                    {
                        ClipRequest.Sent => Done(true),
                        ClipRequest.KeysFailed => Done(false, "keys-failed"),
                        _ => Done(false, "needs-setup"),
                    };
                case "screenshot":
                    int index = PcScreen.ListMonitors().FirstOrDefault(m => m.Primary)?.Index ?? 0;
                    byte[] png = await Task.Run(() => PcScreen.CapturePng(index));
                    string file = await SaveScreenshotAsync(AppSettings.ScreenshotsFolder, DateTime.Now, png);
                    return Done(true, Path.GetFileName(file));
                case "lock":
                    PcPower.Run("lock", 0);
                    return Done(true);
                default:
                    return Done(false, "unknown");
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"quick '{id}' failed: {ex.Message}");
            return Done(false, "error");
        }
    }

    /// <summary>File name of a screenshot; with milliseconds, so two in the same second don't overwrite each other.</summary>
    public static string ScreenshotName(DateTime when) => $"Captura {when:yyyy-MM-dd HH.mm.ss.fff}.png";

    /// <summary>Saves a screenshot without replacing an earlier capture if timestamps collide.</summary>
    public static async Task<string> SaveScreenshotAsync(string folder, DateTime when, byte[] png)
    {
        Directory.CreateDirectory(folder);
        string baseName = Path.GetFileNameWithoutExtension(ScreenshotName(when));
        for (int suffix = 1; ; suffix++)
        {
            string name = suffix == 1 ? baseName + ".png" : $"{baseName} ({suffix}).png";
            string path = Path.Combine(folder, name);
            try
            {
                await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, System.IO.FileShare.None);
                await stream.WriteAsync(png);
                return path;
            }
            catch (IOException) when (File.Exists(path)) { }
        }
    }

    private static QuickResult Done(bool ok, string? message = null) => new(ok, message, Snapshot());
}
