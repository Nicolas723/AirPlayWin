using System.Runtime.InteropServices;

namespace AirPlayWin.Native;

/// <summary>P/Invoke bindings for airplay_core.dll (see native/airplay_core/airplay_core.h).</summary>
internal static partial class ApcNative
{
    private const string Dll = "airplay_core.dll";

    public const int ExpectedVersion = 5;

    public enum EventType
    {
        Started = 1,
        Stopped = 2,
        ClientConnected = 3,
        ClientDisconnected = 4,
        MirrorStart = 5,
        MirrorStop = 6,
        AudioStart = 7,
        Metadata = 8,
        Volume = 9,
        CoverArt = 10,
        Progress = 11,
        AudioFlush = 12,
        Dacp = 13,
        AudioActivity = 14,
        Pin = 15,
        Recording = 16,
        VideoPlay = 17,
        VideoStop = 18,
    }

    [LibraryImport(Dll, EntryPoint = "apc_copy_coverart")]
    public static unsafe partial int CopyCoverArt(byte* buf, int buflen);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void EventCallback(int type, IntPtr dataUtf8, IntPtr user);

    [LibraryImport(Dll, EntryPoint = "apc_version")]
    public static partial int Version();

    [DllImport(Dll, EntryPoint = "apc_set_event_callback", CallingConvention = CallingConvention.Cdecl)]
    public static extern void SetEventCallback(EventCallback? cb, IntPtr user);

    [LibraryImport(Dll, EntryPoint = "apc_set_log_file", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int SetLogFile(string pathUtf8);

    [LibraryImport(Dll, EntryPoint = "apc_set_window")]
    public static partial void SetWindow(IntPtr hwnd);

    [LibraryImport(Dll, EntryPoint = "apc_start", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Start(int argc, string[] argv);

    [LibraryImport(Dll, EntryPoint = "apc_stop")]
    public static partial int Stop(int timeoutMs);

    [LibraryImport(Dll, EntryPoint = "apc_set_local_volume")]
    public static partial void SetLocalVolume(double gain);

    [LibraryImport(Dll, EntryPoint = "apc_set_audio_device", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int SetAudioDevice(string? deviceId);

    [LibraryImport(Dll, EntryPoint = "apc_record_start", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int RecordStart(string pathBase);

    [LibraryImport(Dll, EntryPoint = "apc_record_stop")]
    public static partial void RecordStop();

    [LibraryImport(Dll, EntryPoint = "apc_is_running")]
    public static partial int IsRunning();
}
