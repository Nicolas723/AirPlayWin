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
    /// <summary>Resize the window to the iPhone's aspect ratio while mirroring.</summary>
    public bool AutoFitWindow { get; set; } = true;
    /// <summary>Require a one-time PIN for new devices (remembered afterwards).</summary>
    public bool RequirePin { get; set; } = false;
    /// <summary>WinRT audio render device id ("" = Windows default).</summary>
    public string AudioDeviceId { get; set; } = "";
    public bool CheckUpdates { get; set; } = true;
    /// <summary>Download new versions in the background and install them (installed copies only).</summary>
    public bool AutoInstallUpdates { get; set; } = true;
    /// <summary>Paired phones may use the mouse/keyboard, presentation remote and power controls.</summary>
    public bool AllowRemoteControl { get; set; } = true;

    public static string PairingRegisterPath => Path.Combine(Folder, "paired-devices.register");
    public static string RecordingsFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "AirPlayWin");
    public static string ScreenshotsFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "AirPlayWin");
    /// <summary>Receiver output volume slider (0..1).</summary>
    public double Volume { get; set; } = 1.0;
    /// <summary>File sharing web server (QR for Safari on the iPhone).</summary>
    public bool FileSharingEnabled { get; set; } = true;
    public int FileSharingPort { get; set; } = 8090;
    /// <summary>Shared folder; empty = Downloads\AirPlayWin.</summary>
    public string ShareFolder { get; set; } = "";
    /// <summary>Stable id of this PC for the LAN web app (peer list, pairing).</summary>
    public string InstanceId { get; set; } = "";
    public static string FileDevicesPath => Path.Combine(Folder, "file-devices.json");
    /// <summary>Command ids pinned to the PC window's quick bar, in order (see Commands.QuickBarIds).</summary>
    public List<string> PcQuickBar { get; set; } = Commands.QuickBarIds.Default.ToList();
    /// <summary>The «Actividad» column of the PC window is folded away.</summary>
    public bool ActivityCollapsed { get; set; }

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
            if (File.Exists(FilePath)) return FromJson(File.ReadAllText(FilePath));
        }
        catch
        {
            // unreadable file: fall back to defaults
        }
        return new AppSettings();
    }

    /// <summary>Parses settings.json; a corrupt file gives the defaults and a missing/unknown quick bar is repaired.</summary>
    public static AppSettings FromJson(string json)
    {
        AppSettings s;
        try { s = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings(); }
        catch (JsonException) { s = new AppSettings(); }
        s.PcQuickBar = Commands.QuickBarIds.Sanitize(s.PcQuickBar, Commands.QuickBarIds.Known);
        return s;
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOpts));
    }
}
