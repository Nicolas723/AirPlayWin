using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace AirPlayWin.Native;

/// <summary>
/// DACP (Digital Audio Control Protocol) client: sends play/pause/next/previous to the
/// iPhone that is streaming audio. The sender advertises "iTunes_Ctrl_&lt;DACP-ID&gt;._dacp._tcp.local"
/// via mDNS; commands are HTTP GETs with the "Active-Remote" header it gave us.
/// </summary>
public sealed class DacpRemote : IDisposable
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(3) };

    private readonly string _dacpId;
    private readonly string _activeRemote;
    private IPEndPoint? _endpoint;

    public DacpRemote(string dacpId, string activeRemote)
    {
        _dacpId = dacpId;
        _activeRemote = activeRemote;
    }

    public bool IsResolved => _endpoint is not null;
    public string? Endpoint => _endpoint?.ToString();

    /// <summary>Locates the sender's DACP service. Returns false if it did not answer.</summary>
    public async Task<bool> ResolveAsync(CancellationToken ct = default)
    {
        string service = $"iTunes_Ctrl_{_dacpId}._dacp._tcp.local";
        for (int attempt = 0; attempt < 3 && _endpoint is null; attempt++)
        {
            _endpoint = await Task.Run(() => MdnsQuery.ResolveSrv(service, TimeSpan.FromMilliseconds(1200)), ct);
        }
        AppLog.Write(_endpoint is null ? $"DACP: {service} not found" : $"DACP: {service} -> {_endpoint}");
        return _endpoint is not null;
    }

    public Task<bool> PlayPauseAsync() => SendAsync("playpause");
    public Task<bool> NextAsync() => SendAsync("nextitem");
    public Task<bool> PreviousAsync() => SendAsync("previtem");
    // Note: seeking (setproperty?dacp.playingtime) is rejected by iOS with 400 Bad Request.

    // Note: iOS also answers 200 OK to setproperty?dmcp.device-volume but ignores it, so volume
    // is controlled receiver-side instead (AirPlayReceiver.SetLocalVolume).

    private async Task<bool> SendAsync(string command)
    {
        if (_endpoint is null && !await ResolveAsync()) return false;
        var req = new HttpRequestMessage(HttpMethod.Get, $"http://{_endpoint}/ctrl-int/1/{command}");
        req.Headers.TryAddWithoutValidation("Active-Remote", _activeRemote);
        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            using var resp = await Http.SendAsync(req);
            AppLog.Write($"DACP: {command} -> {(int)resp.StatusCode} {resp.ReasonPhrase} ({sw.ElapsedMilliseconds} ms)");
            return resp.IsSuccessStatusCode;   // iOS answers 204 No Content
        }
        catch (Exception ex)
        {
            AppLog.Write($"DACP: {command} failed: {ex.GetType().Name}: {ex.Message}");
            _endpoint = null;   // port may have changed: re-resolve next time
            return false;
        }
    }

    public void Dispose() { }
}

/// <summary>Minimal one-shot mDNS resolver (SRV + A) over every active IPv4 interface.</summary>
internal static class MdnsQuery
{
    private static readonly IPEndPoint MdnsGroup = new(IPAddress.Parse("224.0.0.251"), 5353);
    private const ushort TypeA = 1, TypeSrv = 33, ClassInQu = 0x8001;

    public static IPEndPoint? ResolveSrv(string name, TimeSpan timeout)
    {
        byte[] query = BuildQuery(name, TypeSrv);
        var sockets = new List<Socket>();
        try
        {
            foreach (var local in LocalIPv4Addresses())
            {
                try
                {
                    var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                    s.Bind(new IPEndPoint(local, 0));   // ephemeral port: legacy unicast reply comes back here
                    s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, local.GetAddressBytes());
                    s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 255);
                    s.SendTo(query, MdnsGroup);
                    sockets.Add(s);
                }
                catch (SocketException) { /* interface not usable */ }
            }

            var deadline = DateTime.UtcNow + timeout;
            var buf = new byte[9000];
            while (DateTime.UtcNow < deadline && sockets.Count > 0)
            {
                var ready = sockets.ToList();
                int waitUs = (int)Math.Max(1000, (deadline - DateTime.UtcNow).TotalMilliseconds * 1000);
                Socket.Select(ready, null, null, waitUs);
                foreach (var s in ready)
                {
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    int n;
                    try { n = s.ReceiveFrom(buf, ref from); } catch (SocketException) { continue; }
                    var result = ParseResponse(buf.AsSpan(0, n).ToArray(), name, ((IPEndPoint)from).Address);
                    if (result is not null) return result;
                }
            }
            return null;
        }
        finally
        {
            foreach (var s in sockets) s.Dispose();
        }
    }

    private static IEnumerable<IPAddress> LocalIPv4Addresses() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.SupportsMulticast &&
                        n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => a.Address);

    private static byte[] BuildQuery(string name, ushort type)
    {
        var ms = new MemoryStream();
        ms.Write(new byte[] { 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0 });   // id=0 flags=0 qd=1
        WriteName(ms, name);
        ms.Write(new[] { (byte)(type >> 8), (byte)type, (byte)(ClassInQu >> 8), unchecked((byte)ClassInQu) });
        return ms.ToArray();
    }

    private static void WriteName(Stream s, string name)
    {
        foreach (var label in name.TrimEnd('.').Split('.'))
        {
            var b = Encoding.UTF8.GetBytes(label);
            s.WriteByte((byte)b.Length);
            s.Write(b);
        }
        s.WriteByte(0);
    }

    /// <summary>Finds the SRV record for `name` and the A record of its target (or uses the sender address).</summary>
    private static IPEndPoint? ParseResponse(byte[] p, string name, IPAddress sender)
    {
        try
        {
            if (p.Length < 12 || (p[2] & 0x80) == 0) return null;   // not a response
            int qd = p[4] << 8 | p[5];
            int rrCount = (p[6] << 8 | p[7]) + (p[8] << 8 | p[9]) + (p[10] << 8 | p[11]);
            int off = 12;
            for (int i = 0; i < qd; i++) { ReadName(p, ref off); off += 4; }

            ushort? port = null;
            string? target = null;
            var addresses = new Dictionary<string, IPAddress>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rrCount; i++)
            {
                string rrName = ReadName(p, ref off);
                ushort type = (ushort)(p[off] << 8 | p[off + 1]);
                int rdLen = p[off + 8] << 8 | p[off + 9];
                int rd = off + 10;
                if (type == TypeSrv && rrName.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    port = (ushort)(p[rd + 4] << 8 | p[rd + 5]);
                    int t = rd + 6;
                    target = ReadName(p, ref t);
                }
                else if (type == TypeA && rdLen == 4)
                {
                    addresses[rrName] = new IPAddress(p.AsSpan(rd, 4));
                }
                off = rd + rdLen;
            }
            if (port is null) return null;
            IPAddress ip = target is not null && addresses.TryGetValue(target, out var a) ? a : sender;
            return new IPEndPoint(ip, port.Value);
        }
        catch (IndexOutOfRangeException)
        {
            return null;   // malformed packet
        }
    }

    private static string ReadName(byte[] p, ref int off)
    {
        var labels = new List<string>();
        int pos = off;
        bool jumped = false;
        for (int guard = 0; guard < 128; guard++)
        {
            int len = p[pos];
            if (len == 0) { pos++; break; }
            if ((len & 0xC0) == 0xC0)
            {
                int ptr = (len & 0x3F) << 8 | p[pos + 1];
                if (!jumped) off = pos + 2;
                jumped = true;
                pos = ptr;
                continue;
            }
            labels.Add(Encoding.UTF8.GetString(p, pos + 1, len));
            pos += len + 1;
        }
        if (!jumped) off = pos;
        return string.Join('.', labels);
    }
}
