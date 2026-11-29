using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace AirPlayWin.Services;

public sealed record PcDisk(string Name, string Label, long Free, long Total);
public sealed record PcTopApp(string Name, double Cpu, long Memory);
public sealed record PcTask(string Name, string Description, double Cpu, long Memory, int Processes);
public sealed record PcStatusInfo(
    double Cpu, long MemUsed, long MemTotal,
    int? Battery, bool? Charging, int? BatteryMinutes,
    double NetDown, double NetUp, long UptimeSeconds,
    IReadOnlyList<PcDisk> Disks, IReadOnlyList<PcTopApp> TopApps);

/// <summary>
/// Live PC stats for the web app: CPU, memory, battery, network speed, uptime, disks and the apps using
/// the most CPU. Rates are computed between consecutive calls (the web app polls every few seconds).
/// </summary>
public static class PcStatus
{
    private static readonly object _gate = new();
    private static readonly System.Text.RegularExpressions.Regex FilterLayer = new(@"-\d{4}$", System.Text.RegularExpressions.RegexOptions.Compiled);
    private static (ulong Idle, ulong Total)? _cpuPrev;
    private static (long Rx, long Tx, long Ticks)? _netPrev;
    private static Dictionary<int, (string Name, TimeSpan Cpu)> _procPrev = [];
    private static long _procPrevTicks;

    public static PcStatusInfo Get()
    {
        lock (_gate)
        {
            double cpu = SampleCpu();
            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            GlobalMemoryStatusEx(ref mem);

            int? battery = null; bool? charging = null; int? batMin = null;
            if (GetSystemPowerStatus(out var ps) && (ps.BatteryFlag & 128) == 0 && ps.BatteryLifePercent != 255)
            {
                battery = ps.BatteryLifePercent;
                charging = ps.ACLineStatus == 1;
                if (ps.BatteryLifeTime != unchecked((uint)-1) && ps.ACLineStatus != 1) batMin = (int)(ps.BatteryLifeTime / 60);
            }

            var (down, up) = SampleNetwork();
            var disks = DriveInfo.GetDrives()
                .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
                .Select(d => new PcDisk(d.Name.TrimEnd('\\'), SafeLabel(d), d.AvailableFreeSpace, d.TotalSize))
                .ToList();

            return new PcStatusInfo(cpu, (long)(mem.ullTotalPhys - mem.ullAvailPhys), (long)mem.ullTotalPhys,
                battery, charging, batMin, down, up, Environment.TickCount64 / 1000, disks, SampleTopApps());
        }
    }

    /// <summary>Battery percent and charging state, or null on desktops (cheap: no process scan).</summary>
    public static (int Percent, bool Charging)? Battery()
    {
        if (!GetSystemPowerStatus(out var ps) || (ps.BatteryFlag & 128) != 0 || ps.BatteryLifePercent == 255) return null;
        return (ps.BatteryLifePercent, ps.ACLineStatus == 1);
    }

    private static string SafeLabel(DriveInfo d)
    {
        try { return d.VolumeLabel; } catch (Exception) { return ""; }
    }

    // ---------- CPU (system-wide, from GetSystemTimes deltas) ----------

    private static double SampleCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        ulong i = idle.Value, total = kernel.Value + user.Value;   // kernel time includes idle time
        if (_cpuPrev is null)
        {
            // first call: take a short second sample so the first value is meaningful
            _cpuPrev = (i, total);
            Thread.Sleep(250);
            if (!GetSystemTimes(out idle, out kernel, out user)) return 0;
            i = idle.Value; total = kernel.Value + user.Value;
        }
        var (pi, pt) = _cpuPrev.Value;
        _cpuPrev = (i, total);
        ulong dt = total - pt, di = i - pi;
        return dt == 0 ? 0 : Math.Clamp(100.0 * (dt - di) / dt, 0, 100);
    }

    // ---------- network (bytes/s across active, non-loopback adapters) ----------

    private static (double Down, double Up) SampleNetwork()
    {
        long rx = 0, tx = 0;
        try
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                // driver filter layers ("Ethernet-QoS Packet Scheduler-0000", "…-WFP … Filter-0000") repeat the adapter's bytes
                if (FilterLayer.IsMatch(n.Name)) continue;
                var st = n.GetIPStatistics();
                rx += st.BytesReceived; tx += st.BytesSent;
            }
        }
        catch (NetworkInformationException) { return (0, 0); }
        long now = Stopwatch.GetTimestamp();
        var prev = _netPrev;
        _netPrev = (rx, tx, now);
        if (prev is null) return (0, 0);
        double secs = (now - prev.Value.Ticks) / (double)Stopwatch.Frequency;
        if (secs <= 0.05) return (0, 0);
        return (Math.Max(0, (rx - prev.Value.Rx) / secs), Math.Max(0, (tx - prev.Value.Tx) / secs));
    }

    // ---------- apps by CPU / memory (grouped by process name): top apps + task manager ----------

    private static readonly Dictionary<string, string> _descriptions = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Every app (processes grouped by name), most CPU first. Thread-safe.</summary>
    public static List<PcTask> Tasks()
    {
        lock (_gate) return SampleApps();
    }

    private static List<PcTopApp> SampleTopApps() =>
        SampleApps().Take(5).Select(t => new PcTopApp(t.Name, t.Cpu, t.Memory)).ToList();

    private static List<PcTask> SampleApps()
    {
        long now = Stopwatch.GetTimestamp();
        double wall = _procPrevTicks == 0 ? 0 : (now - _procPrevTicks) / (double)Stopwatch.Frequency;
        var cur = new Dictionary<int, (string Name, TimeSpan Cpu)>();
        var usage = new Dictionary<string, (double Cpu, long Mem, int Count, int Pid)>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.Id is 0 or 4) continue;   // idle, system
                    string name = p.ProcessName;
                    long mem = p.WorkingSet64;      // readable without opening the process
                    double cpu = 0;
                    try
                    {
                        var t = p.TotalProcessorTime;   // needs access: fails for protected processes
                        cur[p.Id] = (name, t);
                        if (wall > 0 && _procPrev.TryGetValue(p.Id, out var prev) && prev.Name == name)
                            cpu = (t - prev.Cpu).TotalSeconds / wall / Environment.ProcessorCount * 100;
                    }
                    catch (Exception) { }
                    usage.TryGetValue(name, out var u);
                    usage[name] = (u.Cpu + Math.Max(0, cpu), u.Mem + mem, u.Count + 1, u.Pid == 0 ? p.Id : u.Pid);
                }
                catch (Exception) { /* exited meanwhile */ }
            }
        }
        _procPrev = cur;
        _procPrevTicks = now;
        return usage.OrderByDescending(kv => kv.Value.Cpu).ThenByDescending(kv => kv.Value.Mem)
            .Select(kv => new PcTask(kv.Key, Describe(kv.Key, kv.Value.Pid), Math.Round(Math.Min(kv.Value.Cpu, 100), 1), kv.Value.Mem, kv.Value.Count))
            .ToList();
    }

    private static string Describe(string name, int pid)
    {
        if (_descriptions.TryGetValue(name, out var d)) return d;
        d = name;
        try
        {
            using var p = Process.GetProcessById(pid);
            string? desc = p.MainModule?.FileVersionInfo.FileDescription;
            if (!string.IsNullOrWhiteSpace(desc)) d = desc.Trim();
        }
        catch (Exception) { }
        _descriptions[name] = d;
        return d;
    }

    /// <summary>Windows processes that must never be killed from the phone (plus AirPlayWin itself).</summary>
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "csrss", "wininit", "winlogon", "services", "lsass", "smss", "svchost", "dwm", "fontdrvhost", "lsaiso",
        "Registry", "MemCompression", "System", "Idle", "sihost", "ctfmon", "audiodg", "spoolsv", "SecurityHealthService",
        "MsMpEng", "NisSrv", "conhost", "dllhost", "RuntimeBroker", "taskhostw", "WmiPrvSE", "AirPlayWin",
    };

    /// <summary>Ends every process with that name. Returns (closed, error message or null).</summary>
    public static (int Closed, string? Error) EndTask(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Protected.Contains(name)) return (0, "Ese proceso es del sistema y no se puede cerrar desde aquí.");
        int closed = 0, denied = 0;
        foreach (var p in Process.GetProcessesByName(name))
        {
            using (p)
            {
                try { p.Kill(); closed++; }
                catch (Exception) { denied++; }
            }
        }
        AppLog.Write($"task manager: end '{name}' -> {closed} closed, {denied} denied");
        if (closed == 0 && denied > 0) return (0, "Windows no deja cerrarlo (¿se ejecuta como administrador?).");
        return closed == 0 ? (0, "Ya no está abierto.") : (closed, null);
    }

    // ---------- interop ----------

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME64 { public uint Low, High; public readonly ulong Value => ((ulong)High << 32) | Low; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out FILETIME64 idle, out FILETIME64 kernel, out FILETIME64 user);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);
    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);
}
