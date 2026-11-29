using System.Runtime.InteropServices;

namespace AirPlayWin.Services;

/// <summary>An active audio output. <see cref="Id"/> is the IMMDevice id ("{0.0.0.00000000}.{guid}"),
/// which is also what GStreamer's wasapi2sink expects in "device".</summary>
public sealed record AudioEndpoint(string Id, string Name, bool IsDefault);

/// <summary>
/// Windows Core Audio: output devices, the system default output and the master volume.
/// Changing the default output uses IPolicyConfig, an undocumented but long-stable interface
/// (the one the Windows sound settings use; also used by SoundSwitch, EarTrumpet, etc.).
/// </summary>
public static class PcAudio
{
    public static List<AudioEndpoint> ListOutputs()
    {
        var result = new List<AudioEndpoint>();
        var en = NewEnumerator();
        try
        {
            string? defaultId = DefaultOutputId(en);
            Check(en.EnumAudioEndpoints(EDataFlow.Render, DEVICE_STATE_ACTIVE, out var col));
            Check(col.GetCount(out uint n));
            for (uint i = 0; i < n; i++)
            {
                Check(col.Item(i, out var dev));
                try
                {
                    Check(dev.GetId(out string id));
                    result.Add(new AudioEndpoint(id, FriendlyName(dev) ?? id, id == defaultId));
                }
                finally { Marshal.ReleaseComObject(dev); }
            }
            Marshal.ReleaseComObject(col);
        }
        finally { Marshal.ReleaseComObject(en); }
        return result.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static string? DefaultOutputId()
    {
        var en = NewEnumerator();
        try { return DefaultOutputId(en); }
        finally { Marshal.ReleaseComObject(en); }
    }

    /// <summary>Makes <paramref name="id"/> the Windows default output (all roles: console, multimedia, communications).</summary>
    public static void SetDefaultOutput(string id)
    {
        var policy = (IPolicyConfig)new CPolicyConfigClient();
        try
        {
            foreach (var role in new[] { ERole.Console, ERole.Multimedia, ERole.Communications })
                Check(policy.SetDefaultEndpoint(id, role));
        }
        finally { Marshal.ReleaseComObject(policy); }
        AppLog.Write("pc audio: default output -> " + id);
    }

    /// <summary>Master volume (0..1) and mute of the default output.</summary>
    public static (float Volume, bool Muted) GetMaster()
    {
        var vol = DefaultEndpointVolume(out var release);
        try
        {
            Check(vol.GetMasterVolumeLevelScalar(out float v));
            Check(vol.GetMute(out bool m));
            return (v, m);
        }
        finally { release(); }
    }

    public static void SetMaster(float? volume, bool? muted)
    {
        var vol = DefaultEndpointVolume(out var release);
        try
        {
            var ctx = Guid.Empty;
            if (volume is { } v) Check(vol.SetMasterVolumeLevelScalar(Math.Clamp(v, 0f, 1f), ref ctx));
            if (muted is { } m) Check(vol.SetMute(m, ref ctx));
        }
        finally { release(); }
    }

    // ---------- helpers ----------

    private static IMMDeviceEnumerator NewEnumerator() => (IMMDeviceEnumerator)new MMDeviceEnumerator();

    private static string? DefaultOutputId(IMMDeviceEnumerator en)
    {
        if (en.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out var dev) != 0 || dev is null) return null;
        try { return dev.GetId(out string id) == 0 ? id : null; }
        finally { Marshal.ReleaseComObject(dev); }
    }

    private static IAudioEndpointVolume DefaultEndpointVolume(out Action release)
    {
        var en = NewEnumerator();
        IMMDevice? dev = null;
        try
        {
            Check(en.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out dev));
            var iid = typeof(IAudioEndpointVolume).GUID;
            Check(dev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out object o));
            var vol = (IAudioEndpointVolume)o;
            var d = dev;
            release = () => { Marshal.ReleaseComObject(vol); Marshal.ReleaseComObject(d); Marshal.ReleaseComObject(en); };
            return vol;
        }
        catch
        {
            if (dev is not null) Marshal.ReleaseComObject(dev);
            Marshal.ReleaseComObject(en);
            throw;
        }
    }

    private static string? FriendlyName(IMMDevice dev)
    {
        if (dev.OpenPropertyStore(STGM_READ, out var store) != 0) return null;
        try
        {
            var key = PKEY_Device_FriendlyName;
            if (store.GetValue(ref key, out var pv) != 0) return null;
            try { return pv.vt == VT_LPWSTR ? Marshal.PtrToStringUni(pv.p) : null; }
            finally { PropVariantClear(ref pv); }
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    private static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

    // ---------- COM interop ----------

    private const int DEVICE_STATE_ACTIVE = 1, CLSCTX_ALL = 23, STGM_READ = 0;
    private const ushort VT_LPWSTR = 31;
    private static readonly PROPERTYKEY PKEY_Device_FriendlyName = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);

    private enum EDataFlow { Render = 0, Capture = 1, All = 2 }
    private enum ERole { Console = 0, Multimedia = 1, Communications = 2 }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPERTYKEY(Guid fmtid, int pid) { public Guid fmtid = fmtid; public int pid = pid; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPVARIANT { public ushort vt, r1, r2, r3; public IntPtr p; public IntPtr p2; }

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PROPVARIANT pvar);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] private class MMDeviceEnumerator;
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] private class CPolicyConfigClient;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(EDataFlow flow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow flow, ERole role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore properties);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PROPERTYKEY key);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
        [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
        [PreserveSig] int Commit();
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    /// <summary>Undocumented (Windows 7+): the vtable order below is what every Windows version since 7 uses.</summary>
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat(IntPtr a, IntPtr b);
        [PreserveSig] int GetDeviceFormat(IntPtr a, int b, IntPtr c);
        [PreserveSig] int ResetDeviceFormat(IntPtr a);
        [PreserveSig] int SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetProcessingPeriod(IntPtr a, int b, IntPtr c, IntPtr d);
        [PreserveSig] int SetProcessingPeriod(IntPtr a, IntPtr b);
        [PreserveSig] int GetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int SetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int GetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int SetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, ERole role);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int visible);
    }
}
