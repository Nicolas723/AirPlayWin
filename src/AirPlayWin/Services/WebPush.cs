using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AirPlayWin.Services;

public sealed record PushSubscription(string Endpoint, string P256dh, string Auth, string Device, DateTime Created);

/// <summary>
/// Standard Web Push, without third-party services: VAPID (RFC 8292) identifies this PC to the browser's
/// push service (Apple's for iPhone web apps) and the payload is end-to-end encrypted with aes128gcm (RFC 8291).
/// iOS requires the web app to be served over HTTPS (Tailscale "serve") and added to the home screen.
/// </summary>
public static class WebPush
{
    private const string Subject = "https://github.com/Nicolas723/AirPlayWin";
    private static readonly object _gate = new();
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static Store? _store;

    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AirPlayWin", "push.json");

    private sealed class Store
    {
        public string VapidPrivatePkcs8 { get; set; } = "";
        public List<PushSubscription> Subscriptions { get; set; } = [];
    }

    // ---------- keys & subscriptions ----------

    /// <summary>VAPID public key (uncompressed P-256 point, base64url) for pushManager.subscribe().</summary>
    public static string PublicKey
    {
        get
        {
            using var key = LoadKey();
            var p = key.ExportParameters(false);
            return B64Url([0x04, .. p.Q.X!, .. p.Q.Y!]);
        }
    }

    public static int Count { get { lock (_gate) return Load().Subscriptions.Count; } }

    public static void Subscribe(string endpoint, string p256dh, string auth, string device)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var u) || u.Scheme != "https") throw new ArgumentException("endpoint");
        if (FromB64Url(p256dh).Length != 65 || FromB64Url(auth).Length < 16) throw new ArgumentException("keys");
        lock (_gate)
        {
            var s = Load();
            s.Subscriptions.RemoveAll(x => x.Endpoint == endpoint);
            s.Subscriptions.Add(new PushSubscription(endpoint, p256dh, auth, device, DateTime.UtcNow));
            Save(s);
        }
        AppLog.Write($"push: subscribed {device} ({u.Host})");
    }

    public static void Unsubscribe(string endpoint)
    {
        lock (_gate)
        {
            var s = Load();
            if (s.Subscriptions.RemoveAll(x => x.Endpoint == endpoint) > 0) Save(s);
        }
    }

    public static void Clear()
    {
        lock (_gate) { var s = Load(); s.Subscriptions.Clear(); Save(s); }
    }

    // ---------- sending ----------

    /// <summary>Sends a notification to every subscribed device (fire-and-forget safe). Returns how many accepted it.</summary>
    public static async Task<int> NotifyAsync(string title, string body, string? url = null, string? tag = null)
    {
        List<PushSubscription> subs;
        lock (_gate) subs = [.. Load().Subscriptions];
        if (subs.Count == 0) return 0;
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new { title, body, url = url ?? "/", tag });
        int ok = 0;
        foreach (var sub in subs)
        {
            try
            {
                var status = await SendAsync(sub, payload);
                if (status is HttpStatusCode.Created or HttpStatusCode.OK or HttpStatusCode.Accepted) ok++;
                else if (status is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                {
                    Unsubscribe(sub.Endpoint);   // the device removed the app or revoked permission
                    AppLog.Write($"push: subscription of {sub.Device} expired ({(int)status}), removed");
                }
                else AppLog.Write($"push: {sub.Device} -> HTTP {(int)status}");
            }
            catch (Exception ex) { AppLog.Write($"push: {sub.Device} failed: {ex.Message}"); }
        }
        return ok;
    }

    private static async Task<HttpStatusCode> SendAsync(PushSubscription sub, byte[] payload)
    {
        var endpoint = new Uri(sub.Endpoint);
        byte[] body = Encrypt(payload, FromB64Url(sub.P256dh), FromB64Url(sub.Auth));
        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
        req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        req.Content.Headers.ContentEncoding.Add("aes128gcm");
        req.Headers.TryAddWithoutValidation("TTL", "86400");
        req.Headers.TryAddWithoutValidation("Urgency", "normal");
        req.Headers.TryAddWithoutValidation("Authorization", $"vapid t={VapidJwt(endpoint.GetLeftPart(UriPartial.Authority))}, k={PublicKey}");
        using var resp = await Http.SendAsync(req);
        return resp.StatusCode;
    }

    /// <summary>RFC 8292: ES256 JWT for the push service's origin.</summary>
    private static string VapidJwt(string audience)
    {
        string header = B64Url(Encoding.UTF8.GetBytes("{\"typ\":\"JWT\",\"alg\":\"ES256\"}"));
        long exp = DateTimeOffset.UtcNow.AddHours(12).ToUnixTimeSeconds();
        string claims = B64Url(JsonSerializer.SerializeToUtf8Bytes(new { aud = audience, exp, sub = Subject }));
        using var key = LoadKey();
        byte[] sig = key.SignData(Encoding.ASCII.GetBytes(header + "." + claims), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return header + "." + claims + "." + B64Url(sig);
    }

    /// <summary>RFC 8291 / RFC 8188: single-record aes128gcm encryption of the payload.</summary>
    private static byte[] Encrypt(byte[] payload, byte[] uaPublic, byte[] authSecret)
    {
        using var asKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var asParams = asKey.ExportParameters(false);
        byte[] asPublic = [0x04, .. asParams.Q.X!, .. asParams.Q.Y!];

        using var ua = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = uaPublic[1..33], Y = uaPublic[33..65] },
        });
        byte[] ecdhSecret = asKey.DeriveRawSecretAgreement(ua.PublicKey);

        byte[] keyInfo = [.. Encoding.ASCII.GetBytes("WebPush: info"), 0, .. uaPublic, .. asPublic];
        byte[] ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, ecdhSecret, 32, authSecret, keyInfo);
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] cek = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, [.. Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm"), 0]);
        byte[] nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, [.. Encoding.ASCII.GetBytes("Content-Encoding: nonce"), 0]);

        byte[] plain = [.. payload, 0x02];   // 0x02 = padding delimiter of the last (only) record
        byte[] cipher = new byte[plain.Length];
        byte[] tag = new byte[16];
        using (var gcm = new AesGcm(cek, 16)) gcm.Encrypt(nonce, plain, cipher, tag);

        int rs = 4096;   // record size (one record)
        byte[] header = [.. salt, (byte)(rs >> 24), (byte)(rs >> 16), (byte)(rs >> 8), (byte)rs, (byte)asPublic.Length, .. asPublic];
        return [.. header, .. cipher, .. tag];
    }

    // ---------- storage ----------

    private static ECDsa LoadKey()
    {
        var key = ECDsa.Create();
        key.ImportPkcs8PrivateKey(Convert.FromBase64String(LoadLocked().VapidPrivatePkcs8), out _);
        return key;
    }

    private static Store LoadLocked() { lock (_gate) return Load(); }

    private static Store Load()
    {
        if (_store is not null) return _store;
        try
        {
            if (File.Exists(FilePath)) _store = JsonSerializer.Deserialize<Store>(File.ReadAllText(FilePath));
        }
        catch (Exception ex) { AppLog.Write("push: load failed: " + ex.Message); }
        _store ??= new Store();
        if (string.IsNullOrEmpty(_store.VapidPrivatePkcs8))
        {
            using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            _store.VapidPrivatePkcs8 = Convert.ToBase64String(k.ExportPkcs8PrivateKey());
            Save(_store);
        }
        return _store;
    }

    private static void Save(Store s)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromB64Url(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}
