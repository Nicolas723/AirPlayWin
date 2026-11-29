using System.Security.Cryptography;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace AirPlayWin.Services;

/// <summary>What Windows is playing (from the system media controls), for the web app's remote.</summary>
public sealed record PcMediaState(
    string App, string Title, string Artist, string Album, bool Playing,
    bool CanPlayPause, bool CanNext, bool CanPrevious,
    double? Position, double? Duration, string? ArtVersion);

/// <summary>
/// Reads and controls the media session Windows shows in its volume flyout (Spotify, browsers, VLC, …)
/// through GlobalSystemMediaTransportControlsSessionManager. AirPlayWin's own session (AirPlay audio)
/// is skipped: that one is controlled from the iPhone itself.
/// </summary>
public static class PcMedia
{
    private static GlobalSystemMediaTransportControlsSessionManager? _manager;
    private static readonly SemaphoreSlim _gate = new(1, 1);
    private static string _artKey = "";
    private static byte[]? _art;
    private static string? _artType, _artVersion;

    private static async Task<GlobalSystemMediaTransportControlsSessionManager> ManagerAsync()
        => _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

    private static bool IsOwn(GlobalSystemMediaTransportControlsSession s)
        => s.SourceAppUserModelId.Contains("AirPlayWin", StringComparison.OrdinalIgnoreCase);

    /// <summary>The session to show: Windows' current one, else whichever is playing, else the first.</summary>
    private static async Task<GlobalSystemMediaTransportControlsSession?> SessionAsync()
    {
        var m = await ManagerAsync();
        var current = m.GetCurrentSession();
        if (current is not null && !IsOwn(current)) return current;
        var others = m.GetSessions().Where(s => !IsOwn(s)).ToList();
        return others.FirstOrDefault(s => s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            ?? others.FirstOrDefault();
    }

    public static async Task<PcMediaState?> GetStateAsync()
    {
        await _gate.WaitAsync();
        try
        {
            var s = await SessionAsync();
            if (s is null) return null;
            var props = await s.TryGetMediaPropertiesAsync();
            var info = s.GetPlaybackInfo();
            var c = info?.Controls;
            var tl = s.GetTimelineProperties();

            string title = props?.Title ?? "", artist = props?.Artist ?? "", album = props?.AlbumTitle ?? "";
            if (title.Length == 0 && artist.Length == 0 && info?.PlaybackStatus is not
                (GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing or GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused))
                return null;

            await UpdateArtAsync(s.SourceAppUserModelId + "|" + title + "|" + artist + "|" + album, props?.Thumbnail);

            double? duration = tl is not null && tl.EndTime > TimeSpan.Zero ? (tl.EndTime - tl.StartTime).TotalSeconds : null;
            double? position = null;
            if (duration is not null && tl is not null)
            {
                var pos = tl.Position;
                // the position is only refreshed now and then: extrapolate while playing
                if (info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing && tl.LastUpdatedTime.Year > 2000)
                    pos += DateTimeOffset.Now - tl.LastUpdatedTime;
                position = Math.Clamp(pos.TotalSeconds, 0, duration.Value);
            }

            return new PcMediaState(
                AppName(s.SourceAppUserModelId), title, artist, album,
                info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                c?.IsPlayPauseToggleEnabled == true || c?.IsPlayEnabled == true || c?.IsPauseEnabled == true,
                c?.IsNextEnabled == true, c?.IsPreviousEnabled == true,
                position, duration, _art is null ? null : _artVersion);
        }
        finally { _gate.Release(); }
    }

    /// <summary>"playpause", "next" or "prev". Returns false if there is no session or the app refused.</summary>
    public static async Task<bool> CommandAsync(string action)
    {
        var s = await SessionAsync();
        if (s is null) return false;
        return action switch
        {
            "playpause" => await s.TryTogglePlayPauseAsync(),
            "next" => await s.TrySkipNextAsync(),
            "prev" => await s.TrySkipPreviousAsync(),
            _ => false,
        };
    }

    public static (byte[] Data, string Type)? Art => _art is null ? null : (_art, _artType ?? "image/jpeg");

    private static async Task UpdateArtAsync(string key, IRandomAccessStreamReference? thumb)
    {
        if (key == _artKey) return;
        _artKey = key;
        _art = null;
        if (thumb is null) return;
        try
        {
            using var stream = await thumb.OpenReadAsync();
            if (stream.Size is 0 or > 8_000_000) return;
            var buf = new byte[stream.Size];
            using var reader = new DataReader(stream);
            await reader.LoadAsync((uint)stream.Size);
            reader.ReadBytes(buf);
            _art = buf;
            // some apps report a list ("image/jpeg,image/jpe,image/jpg"): keep the first type
            string type = (stream.ContentType ?? "").Split(',')[0].Trim();
            _artType = type.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ? type : "image/jpeg";
            _artVersion = Convert.ToHexString(SHA1.HashData(buf))[..12].ToLowerInvariant();
        }
        catch (Exception ex) { AppLog.Write("pc media: thumbnail failed: " + ex.Message); }
    }

    /// <summary>Friendly name from the app id ("Spotify.exe", "MSEdge", "SpotifyAB.SpotifyMusic_…!Spotify", …).</summary>
    private static string AppName(string aumid)
    {
        string id = aumid.ToLowerInvariant();
        if (id.Contains("spotify")) return "Spotify";
        if (id.Contains("msedge")) return "Microsoft Edge";
        if (id.Contains("chrome")) return "Google Chrome";
        if (id.Contains("firefox") || id == "308046b0af4a39cb") return "Firefox";
        if (id.Contains("opera")) return "Opera";
        if (id.Contains("brave")) return "Brave";
        if (id.Contains("vlc")) return "VLC";
        if (id.Contains("zunemusic") || id.Contains("media.player")) return "Reproductor multimedia";
        if (id.Contains("zunevideo")) return "Películas y TV";
        if (id.Contains("applemusic") || id.Contains("itunes")) return "Apple Music";
        if (id.Contains("discord")) return "Discord";
        string name = aumid;
        int bang = name.LastIndexOf('!');
        if (bang >= 0) name = name[(bang + 1)..];
        name = Path.GetFileNameWithoutExtension(name);
        return name.Length == 0 ? "Windows" : char.ToUpper(name[0]) + name[1..];
    }
}
