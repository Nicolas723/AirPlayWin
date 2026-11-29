namespace AirPlayWin.Services;

public sealed record AudioDevice(string Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Audio outputs for AirPlayWin's own playback. Ids are IMMDevice ids, as wasapi2sink expects in "device".</summary>
public static class AudioDevices
{
    public const string DefaultName = "Predeterminado de Windows";

    public static async Task<List<AudioDevice>> ListOutputsAsync()
    {
        var list = new List<AudioDevice> { new("", DefaultName) };
        try
        {
            list.AddRange((await Task.Run(PcAudio.ListOutputs)).Select(d => new AudioDevice(d.Id, d.Name)));
        }
        catch (Exception ex)
        {
            AppLog.Write("audio device enumeration failed: " + ex.Message);
        }
        return list;
    }

    /// <summary>Older versions stored WinRT ids (\?\SWD#MMDEVAPI#{0.0.0.00000000}.{guid}#{...}); keep only the IMMDevice part.</summary>
    public static string Normalize(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        int i = id.IndexOf("MMDEVAPI#", StringComparison.OrdinalIgnoreCase);
        if (i < 0) return id;
        string rest = id[(i + "MMDEVAPI#".Length)..];
        int j = rest.IndexOf("#{", StringComparison.Ordinal);
        return j > 0 ? rest[..j] : rest;
    }

    /// <summary>GStreamer launch-string fragment. Always wasapi2sink so the device can be switched live.</summary>
    public static string SinkFor(string deviceId)
    {
        if (string.IsNullOrEmpty(deviceId)) return "wasapi2sink";
        // gst_parse: backslashes and quotes inside a quoted value must be escaped
        string escaped = deviceId.Replace("\\", "\\\\").Replace("\"", "\\\"");
        return $"wasapi2sink device=\"{escaped}\"";
    }
}
