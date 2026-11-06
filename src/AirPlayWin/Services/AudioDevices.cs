using Windows.Devices.Enumeration;

namespace AirPlayWin.Services;

public sealed record AudioDevice(string Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Lists audio outputs; the Id is what GStreamer's wasapi2sink expects in "device".</summary>
public static class AudioDevices
{
    public static async Task<List<AudioDevice>> ListOutputsAsync()
    {
        var list = new List<AudioDevice> { new("", "Predeterminado de Windows") };
        try
        {
            var devices = await DeviceInformation.FindAllAsync(DeviceClass.AudioRender);
            list.AddRange(devices.Where(d => d.IsEnabled).OrderBy(d => d.Name).Select(d => new AudioDevice(d.Id, d.Name)));
        }
        catch (Exception ex)
        {
            AppLog.Write("audio device enumeration failed: " + ex.Message);
        }
        return list;
    }

    /// <summary>GStreamer launch-string fragment for the chosen output ("" = default sink).</summary>
    public static string SinkFor(string deviceId)
    {
        if (string.IsNullOrEmpty(deviceId)) return "";
        // gst_parse: backslashes and quotes inside a quoted value must be escaped
        string escaped = deviceId.Replace("\\", "\\\\").Replace("\"", "\\\"");
        return $"wasapi2sink device=\"{escaped}\"";
    }
}
