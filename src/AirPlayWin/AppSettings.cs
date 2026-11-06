using System.Text.Json;

namespace AirPlayWin;

/// <summary>User settings stored in %APPDATA%\AirPlayWin\settings.json.</summary>
public sealed class AppSettings
{
    public string ReceiverName { get; set; } = "AirPlay-PC";
    public string VideoDecoder { get; set; } = "d3d11h264dec";
    /// <summary>Bring the window to front when an iPhone starts mirroring.</summary>
    public bool ShowOnMirror { get; set; } = true;
    public bool StartMinimized { get; set; } = false;
    /// <summary>Puppy mascot at the bottom of the window.</summary>
    public bool PetEnabled { get; set; } = true;
    /// <summary>Receiver output volume slider (0..1).</summary>
    public double Volume { get; set; } = 1.0;
    /// <summary>File sharing web server (QR for Safari on the iPhone).</summary>
    public bool FileSharingEnabled { get; set; } = true;
    public int FileSharingPort { get; set; } = 8090;
    /// <summary>Shared folder; empty = Downloads\AirPlayWin.</summary>
    public string ShareFolder { get; set; } = "";

    public string ResolveShareFolder() =>
        string.IsNullOrWhiteSpace(ShareFolder) ? Path.Combine(KnownFolders.Downloads, "AirPlayWin") : ShareFolder;

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AirPlayWin");
    public static string LogFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AirPlayWin", "logs");
    private static string FilePath => Path.Combine(Folder, "settings.json");

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // corrupt file: fall back to defaults
        }
        return new AppSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOpts));
    }
}
