using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace AirPlayWin.Services;

public sealed record PcDisk(string Name, string Label, long Free, long Total);
public sealed record PcTopApp(string Name, double Cpu, long Memory);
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

    // ---------- apps using the most CPU (grouped by process name) ----------

    private static List<PcTopApp> SampleTopApps()
    {
        long now = Stopwatch.GetTimestamp();
        double wall = _procPrevTicks == 0 ? 0 : (now - _procPrevTicks) / (double)Stopwatch.Frequency;
        var cur = new Dictionary<int, (string Name, TimeSpan Cpu)>();
        var usage = new Dictionary<string, (double Cpu, long Mem)>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.Id is 0 or 4) continue;   // idle, system
                    string name = p.ProcessName;
                    var t = p.TotalProcessorTime;
                    cur[p.Id] = (name, t);
                    double cpu = 0;
                    if (wall > 0 && _procPrev.TryGetValue(p.Id, out var prev) && prev.Name == name)
                        cpu = (t - prev.Cpu).TotalSeconds / wall / Environment.ProcessorCount * 100;
                    usage.TryGetValue(name, out var u);
                    usage[name] = (u.Cpu + Math.Max(0, cpu), u.Mem + p.WorkingSet64);
                }
                catch (Exception) { /* protected or exited process */ }
            }
        }
        _procPrev = cur;
        _procPrevTicks = now;
        return usage.OrderByDescending(kv => kv.Value.Cpu).ThenByDescending(kv => kv.Value.Mem).Take(5)
            .Select(kv => new PcTopApp(kv.Key, Math.Round(Math.Min(kv.Value.Cpu, 100), 1), kv.Value.Mem)).ToList();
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
