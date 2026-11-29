using System.Runtime.InteropServices;

namespace AirPlayWin.Native;

public sealed record ClientInfo(string Name, string Model, string DeviceId);
public sealed record MirrorInfo(int Width, int Height, string Codec);
public sealed record TrackInfo(string Title, string Artist, string Album);

/// <summary>
/// Managed wrapper around airplay_core.dll. Events are raised on native receiver
/// threads: subscribers must marshal to the UI thread themselves.
/// </summary>
public sealed class AirPlayReceiver : IDisposable
{
    // Keep the delegate alive for as long as native code may call it.
    private readonly ApcNative.EventCallback _callback;
    private bool _started;

    public event Action? Started;
    public event Action<int>? Stopped;
    public event Action<ClientInfo>? ClientConnected;
    public event Action? ClientDisconnected;
    public event Action<MirrorInfo>? MirrorStarted;
    public event Action? MirrorStopped;
    /// <summary>ct: 2 = ALAC (music), 4 = AAC, 8 = AAC-ELD (mirroring audio)</summary>
    public event Action<int>? AudioStarted;
    public event Action<TrackInfo>? MetadataChanged;
    /// <summary>0..1 slider position on the iPhone</summary>
    public event Action<double>? VolumeChanged;
    /// <summary>Encoded image bytes (JPEG/PNG), or null when the track has no art.</summary>
    public event Action<byte[]?>? CoverArtChanged;
    /// <summary>(position, duration) in seconds.</summary>
    public event Action<double, double>? ProgressChanged;
    /// <summary>Playback paused, seeking or changing track.</summary>
    public event Action? AudioFlushed;
    /// <summary>(DACP-ID, Active-Remote) credentials to remote-control the sender.</summary>
    public event Action<string, string>? DacpAvailable;
    /// <summary>Audio packets are flowing: (position in seconds or -1, ct). Max 4/s.</summary>
    public event Action<double, int>? AudioActivity;
    /// <summary>A new device must type this PIN on the iPhone.</summary>
    public event Action<string>? PinRequested;
    /// <summary>(recording, path base) — recording started or stopped.</summary>
    public event Action<bool, string>? RecordingChanged;
    /// <summary>AirPlay video (HLS) started (url) / stopped.</summary>
    public event Action<string>? VideoPlayStarted;
    public event Action? VideoPlayStopped;

    /// <summary>Starts recording the mirror session. 0 = ok, -1 already, -2 nothing to record, -3 not running.</summary>
    public int StartRecording(string pathBase) => _started ? ApcNative.RecordStart(pathBase) : -3;
    public void StopRecording() { if (_started) ApcNative.RecordStop(); }

    public AirPlayReceiver()
    {
        _callback = OnNativeEvent;
    }

    /// <summary>Receiver-side output volume (0..1 slider position; perceptual curve applied).</summary>
    /// <summary>Switch the audio output live ("" = follow the Windows default). Returns pipelines updated, -3 if not running.</summary>
    public static int SetAudioDevice(string deviceId) => ApcNative.SetAudioDevice(deviceId);

    public static void SetLocalVolume(double slider) => ApcNative.SetLocalVolume(Math.Clamp(slider, 0, 1) * Math.Clamp(slider, 0, 1));

    public bool IsRunning => _started && ApcNative.IsRunning() != 0;

    /// <summary>Checks that the native DLL (and its GStreamer dependencies) load.</summary>
    public static void EnsureNativeLoaded()
    {
        int v = ApcNative.Version();
        if (v != ApcNative.ExpectedVersion)
            throw new InvalidOperationException($"airplay_core.dll version {v}, expected {ApcNative.ExpectedVersion}");
    }

    public void Start(ReceiverOptions options, IntPtr videoWindow, string? logFile)
    {
        if (_started) throw new InvalidOperationException("Receiver already started (once per process).");
        ApcNative.SetEventCallback(_callback, IntPtr.Zero);
        if (!string.IsNullOrEmpty(logFile))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(logFile)!);
            ApcNative.SetLogFile(logFile);
        }
        ApcNative.SetWindow(videoWindow);
        string[] args = options.ToArgs();
        if (ApcNative.Start(args.Length, args) != 0)
            throw new InvalidOperationException("apc_start failed");
        _started = true;
    }

    /// <summary>Stops the receiver. Returns true if it ended within the timeout.</summary>
    public bool Stop(int timeoutMs = 4000)
    {
        if (!_started) return true;
        int rc = ApcNative.Stop(timeoutMs);
        return rc != 1;
    }

    private void OnNativeEvent(int type, IntPtr dataPtr, IntPtr user)
    {
        try
        {
            string data = Marshal.PtrToStringUTF8(dataPtr) ?? "";
            string[] f = data.Split('\t');
            string F(int i) => i < f.Length ? f[i] : "";

            switch ((ApcNative.EventType)type)
            {
                case ApcNative.EventType.Started: Started?.Invoke(); break;
                case ApcNative.EventType.Stopped: Stopped?.Invoke(int.TryParse(F(0), out var rc) ? rc : -1); break;
                case ApcNative.EventType.ClientConnected: ClientConnected?.Invoke(new ClientInfo(F(0), F(1), F(2))); break;
                case ApcNative.EventType.ClientDisconnected: ClientDisconnected?.Invoke(); break;
                case ApcNative.EventType.MirrorStart:
                    int.TryParse(F(0), out var w); int.TryParse(F(1), out var h);
                    MirrorStarted?.Invoke(new MirrorInfo(w, h, F(2)));
                    break;
                case ApcNative.EventType.MirrorStop: MirrorStopped?.Invoke(); break;
                case ApcNative.EventType.AudioStart: AudioStarted?.Invoke(int.TryParse(F(0), out var ct) ? ct : 0); break;
                case ApcNative.EventType.Metadata: MetadataChanged?.Invoke(new TrackInfo(F(0), F(1), F(2))); break;
                case ApcNative.EventType.Volume:
                    if (TryParseInv(F(0), out var vol)) VolumeChanged?.Invoke(vol);
                    break;
                case ApcNative.EventType.CoverArt:
                    CoverArtChanged?.Invoke(FetchCoverArt());
                    break;
                case ApcNative.EventType.Progress:
                    if (TryParseInv(F(0), out var pos) && TryParseInv(F(1), out var dur))
                        ProgressChanged?.Invoke(pos, dur);
                    break;
                case ApcNative.EventType.AudioFlush: AudioFlushed?.Invoke(); break;
                case ApcNative.EventType.Pin: PinRequested?.Invoke(F(0)); break;
                case ApcNative.EventType.Recording: RecordingChanged?.Invoke(F(0) == "1", F(1)); break;
                case ApcNative.EventType.VideoPlay: VideoPlayStarted?.Invoke(F(0)); break;
                case ApcNative.EventType.VideoStop: VideoPlayStopped?.Invoke(); break;
                case ApcNative.EventType.AudioActivity:
                    if (TryParseInv(F(0), out var apos)) AudioActivity?.Invoke(apos, int.TryParse(F(1), out var act) ? act : 0);
                    break;
                case ApcNative.EventType.Dacp:
                    if (F(0).Length > 0 && F(1).Length > 0) DacpAvailable?.Invoke(F(0), F(1));
                    break;
            }
        }
        catch
        {
            // never let a managed exception unwind into native code
        }
    }

    private static bool TryParseInv(string s, out double v) =>
        double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v);

    private static unsafe byte[]? FetchCoverArt()
    {
        int size = ApcNative.CopyCoverArt(null, 0);
        if (size <= 0) return null;
        var buf = new byte[size];
        fixed (byte* p = buf)
        {
            // art may have been replaced in between: retry once with the new size
            int got = ApcNative.CopyCoverArt(p, buf.Length);
            if (got != size) return got > 0 ? FetchCoverArt() : null;
        }
        return buf;
    }

    public void Dispose()
    {
        Stop();
        if (_started) ApcNative.SetEventCallback(null, IntPtr.Zero);
    }
}

/// <summary>Receiver settings translated into UxPlay command-line arguments.</summary>
public sealed class ReceiverOptions
{
    public string Name { get; init; } = "AirPlay-PC";
    /// <summary>GStreamer H.264 decoder. d3d11h264dec = GPU (DXVA); avdec_h264 = CPU fallback.</summary>
    public string VideoDecoder { get; init; } = "d3d11h264dec";
    public bool RequirePin { get; init; }
    public string PinRegisterFile { get; init; } = "";
    /// <summary>GStreamer audio sink launch fragment ("" = autoaudiosink).</summary>
    public string AudioSink { get; init; } = "";

    public string[] ToArgs()
    {
        var a = new List<string> { "-n", Name, "-nh" };
        if (VideoDecoder == "avdec_h264")
        {
            a.AddRange(["-avdec", "-vs", "d3d11videosink"]);
        }
        else
        {
            // all-GPU path: avoids CPU copies that caused late frames (see docs)
            a.AddRange(["-vd", VideoDecoder, "-vc", "d3d11convert", "-vs", "d3d11videosink"]);
        }
        // AirPlay video (HLS, "-hls") is intentionally not enabled: YouTube playback was unreliable
        // (seeks, mid-video starts). Without it iOS falls back to screen mirroring for video.
        if (RequirePin)
        {
            a.Add("-pin");
            if (PinRegisterFile.Length > 0) a.AddRange(["-reg", PinRegisterFile]);
        }
        if (AudioSink.Length > 0) a.AddRange(["-as", AudioSink]);
        return a.ToArray();
    }
}
