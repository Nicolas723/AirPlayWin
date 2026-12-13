namespace AirPlayWin.Services;

public sealed record QuickSnapshot(bool SoundMuted, bool MicAvailable, bool MicMuted, bool Awake, ClipAvailability Clip);

public sealed record QuickResult(bool Ok, string? Message, QuickSnapshot State);

/// <summary>State and execution of the one-tap quick actions shown in the web app.</summary>
public static class QuickState
{
    public static readonly IReadOnlySet<string> Ids =
        new HashSet<string> { "sound", "mic", "awake", "clip", "screenshot", "lock" };

    public static QuickSnapshot Snapshot()
    {
        var (_, muted) = PcAudio.GetMaster();
        var (micAvailable, micMuted) = PcAudio.GetMic();
        return new QuickSnapshot(muted, micAvailable, micMuted, KeepAwake.IsOn, PcClip.GetAvailability());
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
                    KeepAwake.Set(!KeepAwake.IsOn);
                    return Done(true);
                case "clip":
                    return PcClip.SaveClip() == ClipAvailability.Ready ? Done(true) : Done(false, "needs-setup");
                case "screenshot":
                    int index = PcScreen.ListMonitors().FirstOrDefault(m => m.Primary)?.Index ?? 0;
                    byte[] png = await Task.Run(() => PcScreen.CapturePng(index));
                    Directory.CreateDirectory(AppSettings.ScreenshotsFolder);
                    string file = Path.Combine(AppSettings.ScreenshotsFolder, $"Captura {DateTime.Now:yyyy-MM-dd HH.mm.ss}.png");
                    await File.WriteAllBytesAsync(file, png);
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

    private static QuickResult Done(bool ok, string? message = null) => new(ok, message, Snapshot());
}
