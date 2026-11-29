using System.Net;
using System.Net.Sockets;
using System.Text;

namespace AirPlayWin.FileShare;

public sealed record LanPeer(string Id, string Name, IPAddress Address, int Port, DateTime LastSeen)
{
    public string BaseUrl => $"http://{Address}:{Port}";
}

/// <summary>
/// Minimal mDNS / DNS-SD responder + browser (RFC 6762/6763) for the file-sharing web app:
///  - advertises "&lt;name&gt;._airplaywin._tcp.local" (SRV/TXT) and the host name "&lt;label&gt;.local" (A),
///    so the iPhone home-screen app keeps working when the PC's IP changes;
///  - browses for other AirPlayWin PCs on the LAN, so the web app can list every receiver.
/// Shares UDP 5353 with Bonjour / the AirPlay core (SO_REUSEADDR).
/// </summary>
public sealed class LanDiscovery : IDisposable
{
    private const string ServiceType = "_airplaywin._tcp.local";
    private const ushort TypeA = 1, TypePtr = 12, TypeTxt = 16, TypeSrv = 33, TypeAny = 255;
    private const ushort ClassIn = 1, CacheFlush = 0x8000;
    private const uint Ttl = 120;
    private static readonly IPEndPoint Group = new(IPAddress.Parse("224.0.0.251"), 5353);

    private readonly string _id;
    private readonly string _name;
    private readonly int _port;
    private readonly IPAddress _address;
    private Socket? _socket;
    private CancellationTokenSource? _cts;
    private readonly Dictionary<string, LanPeer> _peers = new();
    private readonly Dictionary<string, IPAddress> _hostCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    /// <summary>DNS host label, e.g. "nykz-airplaywin" → http://nykz-airplaywin.local:8090</summary>
    public string HostLabel { get; }
    public string HostName => HostLabel + ".local";
    private string InstanceName => $"{_name}.{ServiceType}";

    public LanDiscovery(string id, string name, int port, IPAddress address)
    {
        _id = id;
        _name = name.Replace('.', ' ').Trim();
        if (_name.Length == 0) _name = "AirPlayWin";
        _port = port;
        _address = address;
        HostLabel = MakeLabel(name) + "-airplaywin";
    }

    public static string MakeLabel(string name)
    {
        var sb = new StringBuilder();
        foreach (char ch in name.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(ch);
            else if (char.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        string label = sb.ToString().Trim('-');
        if (label.Length > 40) label = label[..40].Trim('-');
        return label.Length == 0 ? "pc" : label;
    }

    /// <summary>Other AirPlayWin PCs seen recently (not including this one).</summary>
    public IReadOnlyList<LanPeer> Peers
    {
        get
        {
            lock (_gate)
            {
                var cutoff = DateTime.UtcNow - TimeSpan.FromSeconds(150);
                foreach (var stale in _peers.Where(p => p.Value.LastSeen < cutoff).Select(p => p.Key).ToList()) _peers.Remove(stale);
                return _peers.Values.OrderBy(p => p.Name).ToList();
            }
        }
    }

    public void Start()
    {
        try
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            s.Bind(new IPEndPoint(IPAddress.Any, 5353));
            s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption(Group.Address, _address));
            s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, _address.GetAddressBytes());
            s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 255);
            s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback, true);
            _socket = s;
        }
        catch (SocketException ex)
        {
            AppLog.Write("lan discovery: cannot open mDNS socket: " + ex.Message);
            return;
        }
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _ = Task.Run(() => ReceiveLoop(ct), ct);
        _ = Task.Run(async () =>
        {
            // announce twice, then browse periodically (peers that start later announce themselves too)
            for (int i = 0; !ct.IsCancellationRequested; i++)
            {
                if (i < 2) Send(BuildRecords(true, true), Group);
                SendQuery();
                await Task.Delay(i < 3 ? 2000 : 30000, ct).ConfigureAwait(false);
            }
        }, ct);
        AppLog.Write($"lan discovery: advertising {InstanceName} at {HostName} ({_address}:{_port})");
    }

    // ---------- receive / respond ----------

    private void ReceiveLoop(CancellationToken ct)
    {
        var buf = new byte[9000];
        while (!ct.IsCancellationRequested && _socket is not null)
        {
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            int n;
            try { n = _socket.ReceiveFrom(buf, ref from); }
            catch (SocketException) { if (ct.IsCancellationRequested) return; continue; }
            catch (ObjectDisposedException) { return; }
            try { Handle(buf.AsSpan(0, n).ToArray(), (IPEndPoint)from); }
            catch (Exception ex) when (ex is IndexOutOfRangeException or ArgumentException) { /* malformed packet */ }
        }
    }

    private void Handle(byte[] p, IPEndPoint from)
    {
        if (p.Length < 12) return;
        ushort id = (ushort)(p[0] << 8 | p[1]);
        bool isResponse = (p[2] & 0x80) != 0;
        int qd = p[4] << 8 | p[5], an = p[6] << 8 | p[7], ns = p[8] << 8 | p[9], ar = p[10] << 8 | p[11];
        int off = 12;

        if (!isResponse)
        {
            var questions = new List<(string name, ushort type)>();
            bool wantSrvTxt = false, wantPtr = false, wantA = false;
            for (int i = 0; i < qd; i++)
            {
                string qn = ReadName(p, ref off);
                ushort qt = (ushort)(p[off] << 8 | p[off + 1]);
                off += 4;
                questions.Add((qn, qt));
                if (Eq(qn, ServiceType) && qt is TypePtr or TypeAny) wantPtr = true;
                if (Eq(qn, InstanceName) && qt is TypeSrv or TypeTxt or TypeAny) wantSrvTxt = true;
                if (Eq(qn, HostName) && qt is TypeA or TypeAny) wantA = true;
            }
            if (!wantPtr && !wantSrvTxt && !wantA) return;
            byte[] reply = BuildRecords(wantPtr, wantPtr || wantSrvTxt, onlyA: wantA && !wantPtr && !wantSrvTxt);
            if (from.Port != 5353)
            {
                // legacy unicast query (RFC 6762 §6.7): reply directly with the same id and questions
                Send(WithLegacyHeader(reply, id, questions), from);
            }
            else
            {
                Send(reply, Group);
            }
            return;
        }

        // response: learn other AirPlayWin instances
        for (int i = 0; i < qd; i++) { ReadName(p, ref off); off += 4; }
        var srv = new Dictionary<string, (int port, string target)>(StringComparer.OrdinalIgnoreCase);
        var txtId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var instances = new List<string>();
        for (int i = 0; i < an + ns + ar; i++)
        {
            string rn = ReadName(p, ref off);
            ushort type = (ushort)(p[off] << 8 | p[off + 1]);
            int rdLen = p[off + 8] << 8 | p[off + 9];
            int rd = off + 10;
            switch (type)
            {
                case TypePtr when Eq(rn, ServiceType):
                    int t = rd; instances.Add(ReadName(p, ref t)); break;
                case TypeSrv:
                    int t2 = rd + 6; srv[rn] = (p[rd + 4] << 8 | p[rd + 5], ReadName(p, ref t2)); break;
                case TypeTxt:
                    foreach (var kv in ReadTxt(p, rd, rdLen))
                        if (kv.StartsWith("id=", StringComparison.Ordinal)) txtId[rn] = kv[3..];
                    break;
                case TypeA when rdLen == 4:
                    lock (_gate) _hostCache[rn] = new IPAddress(p.AsSpan(rd, 4));
                    break;
            }
            off = rd + rdLen;
        }
        foreach (string inst in instances.Concat(srv.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!inst.EndsWith("." + ServiceType, StringComparison.OrdinalIgnoreCase)) continue;
            if (!srv.TryGetValue(inst, out var s) || !txtId.TryGetValue(inst, out var peerId) || peerId == _id) continue;
            IPAddress? ip;
            lock (_gate) _hostCache.TryGetValue(s.target, out ip);
            ip ??= from.Address;
            string name = inst[..^(ServiceType.Length + 1)];
            lock (_gate) _peers[peerId] = new LanPeer(peerId, name, ip, s.port, DateTime.UtcNow);
        }
    }

    private void SendQuery()
    {
        var w = new DnsWriter();
        w.Header(0, 0, qd: 1, an: 0, ar: 0);
        w.Name(ServiceType); w.U16(TypePtr); w.U16(ClassIn);
        Send(w.ToArray(), Group);
    }

    /// <summary>PTR + SRV + TXT + A records for this instance.</summary>
    private byte[] BuildRecords(bool ptr, bool srvTxt, bool onlyA = false)
    {
        var w = new DnsWriter();
        int answers = onlyA ? 1 : (ptr ? 1 : 0) + (srvTxt ? 2 : 0);
        int additional = onlyA ? 0 : 1;   // A record for the SRV target
        w.Header(0, 0x8400, qd: 0, an: answers, ar: additional);
        if (!onlyA)
        {
            if (ptr)
            {
                w.Name(ServiceType); w.U16(TypePtr); w.U16(ClassIn); w.U32(Ttl);
                w.WithLength(() => w.Name(InstanceName));
            }
            if (srvTxt)
            {
                w.Name(InstanceName); w.U16(TypeSrv); w.U16(ClassIn | CacheFlush); w.U32(Ttl);
                w.WithLength(() => { w.U16(0); w.U16(0); w.U16((ushort)_port); w.Name(HostName); });
                w.Name(InstanceName); w.U16(TypeTxt); w.U16(ClassIn | CacheFlush); w.U32(Ttl);
                w.WithLength(() => { w.Txt("id=" + _id); w.Txt("v=1"); });
            }
        }
        w.Name(HostName); w.U16(TypeA); w.U16(ClassIn | CacheFlush); w.U32(Ttl);
        w.WithLength(() => w.Bytes(_address.GetAddressBytes()));
        return w.ToArray();
    }

    private static byte[] WithLegacyHeader(byte[] reply, ushort id, List<(string name, ushort type)> questions)
    {
        // rebuild: same id, echo the questions, then the original records (cache-flush bit cleared is optional)
        var w = new DnsWriter();
        int an = reply[6] << 8 | reply[7], ar = reply[10] << 8 | reply[11];
        w.Header(id, 0x8400, qd: questions.Count, an: an, ar: ar);
        foreach (var (name, type) in questions) { w.Name(name); w.U16(type); w.U16(ClassIn); }
        w.Bytes(reply.AsSpan(12).ToArray());
        return w.ToArray();
    }

    private void Send(byte[] data, EndPoint to)
    {
        try { _socket?.SendTo(data, to); }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException) { }
    }

    // ---------- DNS helpers ----------

    private static bool Eq(string a, string b) => string.Equals(a.TrimEnd('.'), b, StringComparison.OrdinalIgnoreCase);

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

    private static IEnumerable<string> ReadTxt(byte[] p, int start, int len)
    {
        int end = start + len;
        for (int i = start; i < end;)
        {
            int l = p[i];
            if (i + 1 + l > end) yield break;
            yield return Encoding.UTF8.GetString(p, i + 1, l);
            i += 1 + l;
        }
    }

    private sealed class DnsWriter
    {
        private readonly MemoryStream _ms = new();
        public void Header(ushort id, ushort flags, int qd, int an, int ar)
        {
            U16(id); U16(flags); U16((ushort)qd); U16((ushort)an); U16(0); U16((ushort)ar);
        }
        public void U16(ushort v) { _ms.WriteByte((byte)(v >> 8)); _ms.WriteByte((byte)v); }
        public void U32(uint v) { U16((ushort)(v >> 16)); U16((ushort)v); }
        public void Bytes(byte[] b) => _ms.Write(b);
        public void Name(string name)
        {
            // the first label (instance name) may contain dots-free UTF-8 text with spaces
            string[] parts = SplitName(name);
            foreach (var label in parts)
            {
                var b = Encoding.UTF8.GetBytes(label);
                _ms.WriteByte((byte)Math.Min(63, b.Length));
                _ms.Write(b, 0, Math.Min(63, b.Length));
            }
            _ms.WriteByte(0);
        }
        public void Txt(string s)
        {
            var b = Encoding.UTF8.GetBytes(s);
            _ms.WriteByte((byte)b.Length);
            _ms.Write(b);
        }
        public void WithLength(Action body)
        {
            long at = _ms.Position;
            U16(0);
            body();
            long end = _ms.Position;
            ushort len = (ushort)(end - at - 2);
            _ms.Position = at; U16(len); _ms.Position = end;
        }
        public byte[] ToArray() => _ms.ToArray();

        private static string[] SplitName(string name)
        {
            // "<instance>._airplaywin._tcp.local": keep the instance as one label
            int svc = name.IndexOf("._airplaywin._tcp.local", StringComparison.OrdinalIgnoreCase);
            if (svc > 0)
                return [name[..svc], "_airplaywin", "_tcp", "local"];
            return name.TrimEnd('.').Split('.');
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        try { _socket?.Dispose(); } catch { }
        _socket = null;
    }
}
