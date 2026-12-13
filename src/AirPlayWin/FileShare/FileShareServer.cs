using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AirPlayWin.FileShare;

public sealed record SharedFile(string Name, long Size, DateTime Modified);

/// <summary>AirPlayWin's own audio output, controlled from the web app (implemented by the main window).</summary>
public interface IAppAudioOutput
{
    /// <summary>IMMDevice id, "" = follows the Windows default.</summary>
    string DeviceId { get; }
    void SetDevice(string deviceId);
}

/// <summary>
/// LAN web server / web app for exchanging files with iPhones and iPads.
/// One shared folder: uploads land there, and everything in it can be downloaded.
/// Access: a device pairs once (QR session key or a rotating 6-digit code shown in the app) and gets
/// a long-lived token. The web app can be added to the iPhone home screen and lists every AirPlayWin
/// PC on the LAN (mDNS), so files can be sent to any of them without scanning again.
/// </summary>
public sealed class FileShareServer : IAsyncDisposable
{
    private readonly string _key = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
    private WebApplication? _app;
    private readonly string _instanceId;
    private readonly object _pairGate = new();
    private string _pairCode = "";
    private int _failedPairs;
    private DateTime _failWindowStart, _pairLockedUntil;
    private Timer? _codeTimer;

    public DeviceTokens Tokens { get; }
    public LanDiscovery? Discovery { get; private set; }
    public DateTime PairCodeExpires { get; private set; }
    public string PairCode { get { lock (_pairGate) return _pairCode; } }

    /// <summary>Raised (on a timer thread) when the pairing code changes.</summary>
    public event Action<string>? PairCodeChanged;
    /// <summary>Raised (on a server thread) when a new device pairs: device name.</summary>
    public event Action<string>? DevicePaired;

    public string Folder { get; }
    /// <summary>Receiver name shown on the web page ("Conectado a ...").</summary>
    public string DisplayName { get; }
    public int Port { get; private set; }
    public IPAddress? Address { get; private set; }

    /// <summary>URL to put in the QR code (includes the one-time session key used to pair).</summary>
    public string? Url => Address is null ? null : $"http://{Address}:{Port}/?k={_key}";

    /// <summary>Pairing link for another base address (e.g. the Tailscale one): same one-time session key.</summary>
    public string PairUrlFor(string baseUrl) => $"{baseUrl.TrimEnd('/')}/?k={_key}";

    /// <summary>Stable address for the home-screen web app (mDNS host name, survives IP changes).</summary>
    public string? HostUrl => Discovery is null ? null : $"http://{Discovery.HostName}:{Port}";

    /// <summary>Raised (on a server thread) when a file upload completes: (file name, size).</summary>
    public event Action<string, long>? FileReceived;

    /// <summary>Reads the PC clipboard text (set by the UI; must marshal to the UI thread).</summary>
    public Func<Task<string?>>? GetPcClipboard { get; set; }
    /// <summary>PNG of the image on the PC clipboard, or null (set by the UI).</summary>
    public Func<Task<byte[]?>>? GetPcClipboardImage { get; set; }
    /// <summary>Puts an image (any common format) on the PC clipboard; false if it can't be decoded (set by the UI).</summary>
    public Func<byte[], Task<bool>>? SetPcClipboardImage { get; set; }
    /// <summary>Raised (on a server thread) when the phone ends an app from the task manager: process name.</summary>
    public event Action<string>? TaskEnded;

    /// <summary>Raised (on a server thread) when the phone runs an action-pad button: action name.</summary>
    public event Action<string>? ActionRun;

    /// <summary>Raised (on a server thread) when the phone opens a link on the PC.</summary>
    public event Action<string>? LinkOpened;

    /// <summary>Whether paired devices may control the mouse and keyboard (setting, checked on every request).</summary>
    public Func<bool>? RemoteControlAllowed { get; set; }

    /// <summary>AirPlayWin's output device (for /api/audio); null = only the Windows controls are offered.</summary>
    public IAppAudioOutput? AppAudio { get; set; }

    /// <summary>Raised (on a server thread) when the iPhone sends text for the PC clipboard.</summary>
    public event Action<string>? ClipboardReceived;

    public FileShareServer(string folder, string displayName, string instanceId, string tokensPath)
    {
        Folder = folder;
        DisplayName = displayName;
        _instanceId = instanceId;
        Tokens = new DeviceTokens(tokensPath);
        Directory.CreateDirectory(folder);
        RotatePairCode();
    }

    private void RotatePairCode()
    {
        string code;
        lock (_pairGate)
        {
            _pairCode = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            PairCodeExpires = DateTime.UtcNow.AddMinutes(2);
            code = _pairCode;
        }
        PairCodeChanged?.Invoke(code);
    }

    /// <summary>Validates a pairing attempt (QR key or 6-digit code) with brute-force protection.</summary>
    private bool TryPair(string? key, string? code)
    {
        lock (_pairGate)
        {
            var now = DateTime.UtcNow;
            if (key is { Length: > 0 } && CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.ASCII.GetBytes(key), System.Text.Encoding.ASCII.GetBytes(_key)))
                return true;
            if (code is not { Length: 6 } || now < _pairLockedUntil) return false;
            if (code == _pairCode && now < PairCodeExpires) return true;
            if (now - _failWindowStart > TimeSpan.FromMinutes(1)) { _failWindowStart = now; _failedPairs = 0; }
            if (++_failedPairs >= 8) _pairLockedUntil = now.AddMinutes(1);
            return false;
        }
    }

    public async Task StartAsync(int preferredPort)
    {
        Address = FindLanAddress();
        foreach (int port in new[] { preferredPort, 0 })   // 0 = any free port if the preferred one is busy
        {
            try
            {
                _app = Build(port);
                await _app.StartAsync();
                Port = new Uri(_app.Urls.First()).Port;
                AppLog.Write($"file share: {Url} -> {Folder}");
                if (Address is not null)
                {
                    Discovery = new LanDiscovery(_instanceId, DisplayName, Port, Address);
                    Discovery.Start();
                }
                _codeTimer = new Timer(_ => RotatePairCode(), null, TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(2));
                return;
            }
            catch (IOException ex)
            {
                AppLog.Write($"file share: port {port} unavailable ({ex.Message})");
                if (_app is not null) await _app.DisposeAsync();
                _app = null;
            }
        }
        throw new InvalidOperationException("No se pudo iniciar el servidor de archivos.");
    }

    private WebApplication Build(int port)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(k =>
        {
            k.Listen(IPAddress.Any, port);
            k.Limits.MaxRequestBodySize = null;   // videos can be several GB
        });
        var app = builder.Build();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15) });

        app.Use(async (ctx, next) =>
        {
            string path = ctx.Request.Path.Value ?? "/";
            bool api = path.StartsWith("/api/", StringComparison.Ordinal) || path.StartsWith("/files/", StringComparison.Ordinal);
            if (api)
            {
                // the home-screen web app (served by one PC) talks to every paired PC on the LAN
                ctx.Response.Headers["Access-Control-Allow-Origin"] = "*";
                ctx.Response.Headers["Access-Control-Allow-Headers"] = "X-Token, X-File-Name, Content-Type";
                ctx.Response.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
                ctx.Response.Headers["Access-Control-Max-Age"] = "600";
                if (HttpMethods.IsOptions(ctx.Request.Method)) { ctx.Response.StatusCode = 204; return; }
            }
            bool isPublic = path is "/" or "/manifest.webmanifest" or "/icon-180.png" or "/icon-512.png" or "/sw.js" or "/api/info" or "/api/pair"
                            || path.StartsWith("/app/", StringComparison.Ordinal);
            if (!isPublic)
            {
                string? token = ctx.Request.Headers["X-Token"].FirstOrDefault() ?? ctx.Request.Query["t"].FirstOrDefault();
                if (!Tokens.Validate(token))
                {
                    AppLog.Write($"file share: rejected {ctx.Request.Method} {path} from {ctx.Connection.RemoteIpAddress} ({(string.IsNullOrEmpty(token) ? "no X-Token" : "invalid X-Token")})");
                    ctx.Response.StatusCode = 401;
                    await ctx.Response.WriteAsJsonAsync(new { error = "unauthorized" });
                    return;
                }
            }
            if (!path.EndsWith(".png", StringComparison.Ordinal)) ctx.Response.Headers["Cache-Control"] = "no-store";
            await next();
        });

        app.MapGet("/", () => Results.Content(IndexHtml.Value, "text/html; charset=utf-8"));
        // the web app's own files (FileShare\web\...): styles and classic scripts, public like the page itself
        app.MapGet("/app/{**path}", (string? path) =>
        {
            var asset = WebAsset(path);
            byte[]? data = asset is null ? null : TryResource(asset.Value.Resource);
            return data is null ? Results.NotFound() : Results.File(data, asset!.Value.ContentType);
        });

        app.MapGet("/manifest.webmanifest", (HttpContext ctx) =>
        {
            string? t = ctx.Request.Query["t"].FirstOrDefault();
            string start = Tokens.Validate(t) ? "/?t=" + Uri.EscapeDataString(t!) : "/";
            return Results.Json(new
            {
                name = "AirPlayWin",
                short_name = "AirPlayWin",
                start_url = start,
                scope = "/",
                display = "standalone",
                background_color = "#0a0a0a",
                theme_color = "#0a0a0a",
                icons = new object[]
                {
                    new { src = "/icon-180.png", sizes = "180x180", type = "image/png" },
                    new { src = "/icon-512.png", sizes = "512x512", type = "image/png" },
                },
            }, contentType: "application/manifest+json");
        });
        app.MapGet("/sw.js", () => Results.File(Resource("sw.js"), "text/javascript; charset=utf-8"));
        app.MapGet("/icon-180.png", () => Results.File(Resource("icon-180.png"), "image/png"));
        app.MapGet("/icon-512.png", () => Results.File(Resource("icon-512.png"), "image/png"));

        app.MapGet("/api/info", () => Results.Json(new
        {
            id = _instanceId,
            name = DisplayName,
            host = Discovery?.HostName,
            port = Port,
            version = Services.UpdateChecker.CurrentVersion.ToString(3),
            control = RemoteControlAllowed?.Invoke() ?? false,
        }));

        app.MapPost("/api/pair", async (HttpContext ctx) =>
        {
            PairRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<PairRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            if (req is null || !TryPair(req.Key, req.Code?.Trim()))
                return Results.Json(new { error = "invalid" }, statusCode: 403);
            string device = string.IsNullOrWhiteSpace(req.Device) ? "iPhone" : req.Device;
            string token = Tokens.Issue(device);
            if (!string.IsNullOrEmpty(req.Code)) RotatePairCode();   // codes are single-use
            AppLog.Write($"file share: paired device '{device}'");
            DevicePaired?.Invoke(device);
            return Results.Json(new { token, id = _instanceId, name = DisplayName });
        });

        app.MapGet("/api/peers", () =>
        {
            var list = new List<object>
            {
                new { id = _instanceId, name = DisplayName, url = Address is null ? null : $"http://{Address}:{Port}", self = true },
            };
            foreach (var peer in Discovery?.Peers ?? [])
                list.Add(new { id = peer.Id, name = peer.Name, url = peer.BaseUrl, self = false });
            return Results.Json(list);
        });

        app.MapGet("/api/files", () => Results.Json(ListFiles().Select(f => new
        {
            name = f.Name,
            size = f.Size,
            modified = new DateTimeOffset(f.Modified).ToUnixTimeMilliseconds(),
        })));

        app.MapGet("/files/{name}", (string name, HttpContext ctx) =>
        {
            string? path = ResolveExisting(name);
            if (path is null) return Results.NotFound();
            bool inline = ctx.Request.Query.ContainsKey("view");
            return Results.File(path, GetContentType(path), inline ? null : Path.GetFileName(path), enableRangeProcessing: true);
        });

        app.MapGet("/api/clip/image", async () =>
        {
            byte[]? png = GetPcClipboardImage is null ? null : await GetPcClipboardImage();
            return png is null ? Results.NotFound() : Results.File(png, "image/png", "portapapeles.png");
        });

        app.MapPost("/api/clip/image", async (HttpContext ctx) =>
        {
            if (SetPcClipboardImage is null) return Results.NotFound();
            using var ms = new MemoryStream();
            await ctx.Request.Body.CopyToAsync(ms, ctx.RequestAborted);
            if (ms.Length == 0 || ms.Length > 50_000_000) return Results.BadRequest("empty or too big");
            return await SetPcClipboardImage(ms.ToArray()) ? Results.Ok() : Results.Json(new { error = "Formato de imagen no compatible (prueba JPG o PNG)." }, statusCode: 422);
        });

        app.MapGet("/api/clip", async () =>
        {
            string? text = GetPcClipboard is null ? null : await GetPcClipboard();
            return Results.Json(new { text = text ?? "" });
        });

        app.MapPost("/api/clip", async (HttpContext ctx) =>
        {
            using var reader = new StreamReader(ctx.Request.Body, System.Text.Encoding.UTF8);
            string text = await reader.ReadToEndAsync();
            if (text.Length > 100_000) return Results.BadRequest("too long");
            if (text.Length > 0) ClipboardReceived?.Invoke(text);
            return Results.Ok();
        });

        // ---------- mouse & keyboard (touchpad, keyboard, presentation remote) ----------
        app.Map("/api/input", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true)
            {
                ctx.Response.StatusCode = 403;
                await ctx.Response.WriteAsJsonAsync(new { error = "disabled" });
                return;
            }
            var input = new Services.PcInput();
            if (ctx.WebSockets.IsWebSocketRequest)
            {
                // touchpad: one message per gesture step, low latency
                using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
                AppLog.Write($"pc input: remote control connected from {ctx.Connection.RemoteIpAddress}");
                var buf = new byte[16 * 1024];
                try
                {
                    while (ws.State == System.Net.WebSockets.WebSocketState.Open)
                    {
                        var r = await ws.ReceiveAsync(buf, ctx.RequestAborted);
                        if (r.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) break;
                        if (!r.EndOfMessage || r.Count == 0) continue;   // messages are tiny; ignore oversized ones
                        if (RemoteControlAllowed?.Invoke() != true) break;
                        try
                        {
                            using var doc = System.Text.Json.JsonDocument.Parse(buf.AsMemory(0, r.Count));
                            if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array)
                                foreach (var m in doc.RootElement.EnumerateArray()) input.Handle(m);
                            else input.Handle(doc.RootElement);
                        }
                        catch (System.Text.Json.JsonException) { }
                    }
                }
                catch (Exception ex) when (ex is OperationCanceledException or System.Net.WebSockets.WebSocketException) { }
                finally
                {
                    input.ReleaseAll();
                    AppLog.Write("pc input: remote control disconnected");
                }
                return;
            }
            if (!HttpMethods.IsPost(ctx.Request.Method)) { ctx.Response.StatusCode = 405; return; }
            // single commands (presentation remote, special keys)
            try
            {
                using var doc = await System.Text.Json.JsonDocument.ParseAsync(ctx.Request.Body, cancellationToken: ctx.RequestAborted);
                if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array)
                    foreach (var m in doc.RootElement.EnumerateArray()) input.Handle(m);
                else input.Handle(doc.RootElement);
                input.ReleaseAll();
                ctx.Response.StatusCode = 204;
            }
            catch (System.Text.Json.JsonException) { ctx.Response.StatusCode = 400; }
        });

        // ---------- power: lock, sleep, screen off, restart, shut down (now or timed) ----------
        app.MapGet("/api/power", () =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            var s = Services.PcPower.Scheduled;
            return Results.Json(new { scheduled = s is null ? null : new { action = s.Value.Action, due = s.Value.Due.ToUnixTimeMilliseconds() } });
        });

        app.MapPost("/api/power", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            PowerRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<PowerRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            if (req?.Action is null) return Results.BadRequest();
            try
            {
                if (req.Action == "cancel") Services.PcPower.Cancel();
                else if (Services.PcPower.Actions.Contains(req.Action)) Services.PcPower.Run(req.Action, req.Minutes ?? 0);
                else return Results.BadRequest();
            }
            catch (Exception ex) { AppLog.Write("pc power failed: " + ex.Message); return Results.Problem("power action failed"); }
            var s = Services.PcPower.Scheduled;
            return Results.Json(new { scheduled = s is null ? null : new { action = s.Value.Action, due = s.Value.Due.ToUnixTimeMilliseconds() } });
        });

        // ---------- quick actions: one-tap state + toggles ----------
        app.MapGet("/api/quick", () =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            return Results.Json(QuickToJson(Services.QuickState.Snapshot()));
        });

        app.MapPost("/api/quick", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            QuickRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<QuickRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            if (string.IsNullOrEmpty(req?.Id)) return Results.BadRequest();
            if (req.Id == "clip-settings")
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Services.PcClip.SettingsUri) { UseShellExecute = true })?.Dispose(); }
                catch (Exception ex) { AppLog.Write("open clip settings failed: " + ex.Message); return Results.Problem("could not open settings"); }
                return Results.Json(new { ok = true, message = (string?)null, state = QuickToJson(Services.QuickState.Snapshot()) });
            }
            if (!Services.QuickState.Ids.Contains(req.Id)) return Results.BadRequest();
            var r = await Services.QuickState.RunAsync(req.Id);
            return Results.Json(new { ok = r.Ok, message = r.Message, state = QuickToJson(r.State) });
        });

        app.MapGet("/api/captures", () =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            return Results.Json(Services.PcClip.Latest(10).Select(c => new
            {
                name = c.Name, path = c.Path, size = c.Size, modified = new DateTimeOffset(c.Modified).ToUnixTimeMilliseconds(), video = c.IsVideo,
            }));
        });

        // ---------- remote access address (Tailscale), for phones already paired on the LAN ----------
        app.MapGet("/api/remote", async () =>
        {
            var ts = await Services.Tailscale.GetStatusAsync(Port);
            return Results.Json(new
            {
                installed = ts.Installed, running = ts.Running, https = ts.HttpsServing,
                url = ts.BaseUrl(Port),
            });
        });

        // ---------- push notifications (Web Push; needs HTTPS + home-screen app on iOS) ----------
        app.MapGet("/api/push", () => Results.Json(new { key = Services.WebPush.PublicKey, devices = Services.WebPush.Count }));

        app.MapPost("/api/push/subscribe", async (HttpContext ctx) =>
        {
            PushRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<PushRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            if (req?.Endpoint is null || req.Keys?.P256dh is null || req.Keys.Auth is null) return Results.BadRequest();
            try { Services.WebPush.Subscribe(req.Endpoint, req.Keys.P256dh, req.Keys.Auth, string.IsNullOrWhiteSpace(req.Device) ? "iPhone" : req.Device); }
            catch (ArgumentException) { return Results.BadRequest(); }
            return Results.Ok();
        });

        app.MapPost("/api/push/unsubscribe", async (HttpContext ctx) =>
        {
            PushRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<PushRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            if (req?.Endpoint is not null) Services.WebPush.Unsubscribe(req.Endpoint);
            return Results.Ok();
        });

        app.MapPost("/api/push/test", async () =>
        {
            int n = await Services.WebPush.NotifyAsync(DisplayName, "Las notificaciones funcionan ✓", tag: "test");
            return n > 0 ? Results.Ok() : Results.Json(new { error = "El servicio de notificaciones no aceptó el envío." }, statusCode: 502);
        });

        // ---------- live PC status (CPU, memory, battery, network, disks, top apps) ----------
        app.MapGet("/api/status", () =>
        {
            try
            {
                var s = Services.PcStatus.Get();
                return Results.Json(new
                {
                    cpu = Math.Round(s.Cpu, 1), memUsed = s.MemUsed, memTotal = s.MemTotal,
                    battery = s.Battery, charging = s.Charging, batteryMinutes = s.BatteryMinutes,
                    netDown = s.NetDown, netUp = s.NetUp, uptime = s.UptimeSeconds,
                    disks = s.Disks.Select(d => new { name = d.Name, label = d.Label, free = d.Free, total = d.Total }),
                    top = s.TopApps.Select(a => new { name = a.Name, cpu = a.Cpu, mem = a.Memory }),
                });
            }
            catch (Exception ex) { AppLog.Write("status failed: " + ex.Message); return Results.Problem("status unavailable"); }
        });

        // ---------- screenshots of the PC's monitors ----------
        app.MapGet("/api/screens", () =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            try
            {
                return Results.Json(Services.PcScreen.ListMonitors().Select(m => new
                { i = m.Index, name = m.Name, w = m.Width, h = m.Height, primary = m.Primary }));
            }
            catch (Exception ex) { AppLog.Write("screens failed: " + ex.Message); return Results.Problem("no screens"); }
        });

        // live mirror: JPEG frames over a WebSocket with flow control (a new frame only after the phone
        // acknowledges the previous one, so latency never piles up) + touch input on the picture
        app.Map("/api/screen/live", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true || !ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 403; return; }
            int.TryParse(ctx.Request.Query["i"], out int index);
            string qualityProfile = ctx.Request.Query["q"].FirstOrDefault() ?? "balanced";
            qualityProfile = qualityProfile is "smooth" or "balanced" or "sharp" or "max" ? qualityProfile : "balanced";
            (int fps, double jpegQuality) = qualityProfile switch
            {
                "smooth" => (24, 0.5),
                "sharp" => (12, 0.78),
                "max" => (0, 0.82), // native monitor width; no artificial frame interval
                _ => (18, 0.66),
            };
            var monitors = Services.PcScreen.ListMonitors();
            var monitor = monitors.FirstOrDefault(m => m.Index == index) ?? monitors.First(m => m.Primary);
            int requestedW = int.TryParse(ctx.Request.Query["w"], out int w) ? w : 1280;
            int maxW = qualityProfile == "max"
                ? monitor.Width
                : Math.Clamp(requestedW, Math.Min(320, monitor.Width), Math.Min(2560, monitor.Width));
            var desktop = Services.PcScreen.VirtualDesktop(monitors);

            using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
            var ack = new SemaphoreSlim(1, 1);
            var input = new Services.PcInput();
            AppLog.Write($"screen mirror: started ({monitor.Name}, {maxW}px, {qualityProfile}/{(fps == 0 ? "uncapped" : fps.ToString())} fps) from {ctx.Connection.RemoteIpAddress}");

            var receive = Task.Run(async () =>
            {
                var buf = new byte[4096];
                try
                {
                    while (ws.State == System.Net.WebSockets.WebSocketState.Open)
                    {
                        var r = await ws.ReceiveAsync(buf, cts.Token);
                        if (r.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) break;
                        if (!r.EndOfMessage || r.Count == 0) continue;
                        using var doc = System.Text.Json.JsonDocument.Parse(buf.AsMemory(0, r.Count));
                        var msg = doc.RootElement;
                        string t = msg.TryGetProperty("t", out var tv) ? tv.GetString() ?? "" : "";
                        if (t == "ack") { if (ack.CurrentCount == 0) ack.Release(); continue; }
                        if (RemoteControlAllowed?.Invoke() != true) break;
                        if (t == "abs" && msg.TryGetProperty("x", out var x) && msg.TryGetProperty("y", out var y))
                            Services.PcInput.MoveAbsolute(monitor, desktop, x.GetDouble(), y.GetDouble());
                        else input.Handle(msg);   // click / down / up / scroll / key / text
                    }
                }
                catch (Exception) { }
                finally { cts.Cancel(); }
            });

            try
            {
                var minFrame = fps > 0 ? TimeSpan.FromSeconds(1d / fps) : TimeSpan.Zero;
                while (!cts.IsCancellationRequested && ws.State == System.Net.WebSockets.WebSocketState.Open)
                {
                    // wait for the previous frame's ack (2 s timeout recovers from a lost ack)
                    await ack.WaitAsync(TimeSpan.FromSeconds(2), cts.Token);
                    var started = System.Diagnostics.Stopwatch.StartNew();
                    byte[] jpg;
                    try { jpg = await Services.PcScreen.CaptureJpegAsync(monitor.Index, maxW, jpegQuality); }
                    catch (InvalidOperationException) { await Task.Delay(1000, cts.Token); if (ack.CurrentCount == 0) ack.Release(); continue; }   // locked screen
                    await ws.SendAsync(jpg, System.Net.WebSockets.WebSocketMessageType.Binary, true, cts.Token);
                    var left = minFrame - started.Elapsed;
                    if (left > TimeSpan.Zero) await Task.Delay(left, cts.Token);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or System.Net.WebSockets.WebSocketException) { }
            finally
            {
                cts.Cancel();
                input.ReleaseAll();
                try { await receive; } catch (Exception) { }
                AppLog.Write("screen mirror: stopped");
            }
        });

        app.MapGet("/api/screen", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            int.TryParse(ctx.Request.Query["i"], out int index);
            int maxW = int.TryParse(ctx.Request.Query["w"], out int w) ? Math.Clamp(w, 320, 3840) : 1920;
            try { return Results.File(await Services.PcScreen.CaptureJpegAsync(index, maxW), "image/jpeg"); }
            catch (Exception ex) { AppLog.Write("screen capture failed: " + ex.Message); return Results.Problem("capture failed"); }
        });

        // ---------- open windows (switch / minimize / maximize / close) ----------
        app.MapGet("/api/windows", () =>
            RemoteControlAllowed?.Invoke() != true ? Results.Json(new { error = "disabled" }, statusCode: 403)
            : Results.Json(Services.PcWindows.List().Select(w => new { id = w.Handle, title = w.Title, app = w.App, min = w.Minimized, fg = w.Foreground })));

        app.MapPost("/api/windows", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            WindowRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<WindowRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            if (req?.Id is not { } id || req.Action is null) return Results.BadRequest();
            return Services.PcWindows.Act(id, req.Action) ? Results.Ok() : Results.NotFound();
        });

        // ---------- PC file explorer (whole disks; remote-control permission) ----------
        app.MapGet("/api/fs", (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            string path = ctx.Request.Query["path"].ToString();
            if (path.Length == 0)
                return Results.Json(new { path = "", parent = (string?)null, places = Services.PcFiles.Places().Select(p => new { name = p.Name, path = p.Path, kind = p.Kind }) });
            try
            {
                string full = Services.PcFiles.Normalize(path);
                var entries = Services.PcFiles.List(full);
                return Results.Json(new
                {
                    path = full, parent = Services.PcFiles.Parent(full) ?? "",
                    entries = entries.Select(e => new { name = e.Name, dir = e.IsDir, size = e.Size, modified = new DateTimeOffset(e.Modified).ToUnixTimeMilliseconds() }),
                });
            }
            catch (UnauthorizedAccessException) { return Results.Json(new { error = "Sin permiso para abrir esta carpeta." }, statusCode: 422); }
            catch (Exception ex) when (ex is DirectoryNotFoundException or ArgumentException or IOException)
            { return Results.Json(new { error = "La carpeta no existe o no está disponible." }, statusCode: 422); }
        });

        app.MapGet("/api/fs/file", (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            try
            {
                string full = Services.PcFiles.Normalize(ctx.Request.Query["path"].ToString());
                if (!File.Exists(full)) return Results.NotFound();
                bool inline = ctx.Request.Query.ContainsKey("view");
                return Results.File(full, GetContentType(full), inline ? null : Path.GetFileName(full), enableRangeProcessing: true);
            }
            catch (ArgumentException) { return Results.BadRequest(); }
        });

        app.MapPost("/api/fs/upload", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            string target;
            try
            {
                target = Services.PcFiles.UploadTarget(ctx.Request.Query["path"].ToString(),
                                                       Uri.UnescapeDataString(ctx.Request.Headers["X-File-Name"].ToString()));
            }
            catch (Exception) { return Results.Json(new { error = "Carpeta o nombre no válido." }, statusCode: 422); }
            string temp = target + ".part";
            try
            {
                await using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, System.IO.FileShare.None, 1 << 20, useAsync: true))
                    await ctx.Request.Body.CopyToAsync(fs, 1 << 20, ctx.RequestAborted);
                File.Move(temp, target);
            }
            catch (UnauthorizedAccessException)
            {
                try { File.Delete(temp); } catch { }
                return Results.Json(new { error = "Sin permiso para escribir en esta carpeta." }, statusCode: 422);
            }
            catch
            {
                try { File.Delete(temp); } catch { }
                throw;
            }
            long size = new FileInfo(target).Length;
            AppLog.Write($"file explorer: received {Path.GetFileName(target)} ({size} bytes) into {Path.GetDirectoryName(target)}");
            FileReceived?.Invoke(Path.GetFileName(target), size);
            return Results.Json(new { name = Path.GetFileName(target), size });
        });

        // ---------- monitor brightness (DDC/CI) + warm filter ----------
        app.MapGet("/api/display", () =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            return Results.Json(new
            {
                monitors = Services.PcDisplay.List().Select(m => new { i = m.Index, name = m.Name, brightness = m.Brightness }),
                warm = Services.PcDisplay.Warmth,
            });
        });

        app.MapPost("/api/display", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            DisplayRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<DisplayRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            if (req is null) return Results.BadRequest();
            if (req.Brightness is { } b && req.Index is { } i && !Services.PcDisplay.SetBrightness(i, b))
                return Results.Json(new { error = "Ese monitor no permite cambiar el brillo (DDC/CI)." }, statusCode: 422);
            if (req.Warm is { } w && !Services.PcDisplay.SetWarmth(w))
                return Results.Json(new { error = "El driver gráfico no permite el filtro de color." }, statusCode: 422);
            if (req.NightLightSettings == true) Services.QuickActions.Run(new Services.QuickAction("", "Luz nocturna", "", "url", "ms-settings:nightlight"));
            return Results.Json(new { warm = Services.PcDisplay.Warmth });
        });

        // ---------- task manager ----------
        app.MapGet("/api/tasks", () =>
            RemoteControlAllowed?.Invoke() != true ? Results.Json(new { error = "disabled" }, statusCode: 403)
            : Results.Json(Services.PcStatus.Tasks().Select(t => new { name = t.Name, desc = t.Description, cpu = t.Cpu, mem = t.Memory, n = t.Processes })));

        app.MapPost("/api/tasks/end", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            TaskRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<TaskRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            var (closed, error) = Services.PcStatus.EndTask(req?.Name ?? "");
            if (error is null) TaskEnded?.Invoke(req!.Name!);
            return error is null ? Results.Json(new { closed }) : Results.Json(new { error }, statusCode: 422);
        });

        // ---------- action pad (Stream Deck style) ----------
        app.MapGet("/api/actions", () =>
            RemoteControlAllowed?.Invoke() != true ? Results.Json(new { error = "disabled" }, statusCode: 403)
            : Results.Json(Services.QuickActions.Load().Select(a => new { id = a.Id, name = a.Name, icon = a.Icon, kind = a.Kind, target = a.Target })));

        app.MapPut("/api/actions", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            List<ActionDto>? list;
            try { list = await ctx.Request.ReadFromJsonAsync<List<ActionDto>>(); }
            catch (Exception) { return Results.BadRequest(); }
            if (list is null) return Results.BadRequest();
            Services.QuickActions.Save(list.Select(a => new Services.QuickAction(a.Id ?? "", a.Name ?? "", a.Icon ?? "", a.Kind ?? "", a.Target ?? "")).ToList());
            AppLog.Write($"actions: saved {list.Count} from phone");
            return Results.Json(Services.QuickActions.Load().Select(a => new { id = a.Id, name = a.Name, icon = a.Icon, kind = a.Kind, target = a.Target }));
        });

        app.MapPost("/api/actions/run", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            ActionDto? req;
            try { req = await ctx.Request.ReadFromJsonAsync<ActionDto>(); }
            catch (Exception) { return Results.BadRequest(); }
            var action = Services.QuickActions.Load().FirstOrDefault(a => a.Id == req?.Id);
            if (action is null) return Results.NotFound();
            string? error = Services.QuickActions.Run(action);
            if (error is null) ActionRun?.Invoke(action.Name);
            return error is null ? Results.Ok() : Results.Json(new { error }, statusCode: 422);
        });

        // the Windows icon of what a button opens (program, folder, default browser); 404: none, the page draws its own
        app.MapGet("/api/actions/{id}/icon", (string id, HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            var action = Services.QuickActions.Load().FirstOrDefault(a => a.Id == id);
            string? path = action is null ? null : Services.ShellIcons.ResolveTarget(action);
            byte[]? png = path is null ? null : Services.ShellIcons.GetPng(path, ActionIconSize);
            if (png is null) return Results.NotFound();
            ctx.Response.Headers.CacheControl = "private, max-age=86400";   // the URL changes with the target (?v=)
            return Results.File(png, "image/png");
        });

        app.MapGet("/api/actions/apps", () =>
            RemoteControlAllowed?.Invoke() != true ? Results.Json(new { error = "disabled" }, statusCode: 403)
            : Results.Json(Services.QuickActions.StartMenuApps().Select(a => new { name = a.Name, path = a.Path })));

        // ---------- open a link in the PC's default browser ----------
        app.MapPost("/api/open", async (HttpContext ctx) =>
        {
            if (RemoteControlAllowed?.Invoke() != true) return Results.Json(new { error = "disabled" }, statusCode: 403);
            OpenRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<OpenRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            string raw = req?.Url?.Trim() ?? "";
            if (!raw.Contains("://") && raw.Contains('.') && !raw.Contains(' ')) raw = "https://" + raw;   // "youtube.com/…"
            // only web links: never file paths, programs or other URL schemes
            if (raw.Length > 4000 || !Uri.TryCreate(raw, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
                return Results.BadRequest("only http/https links");
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })?.Dispose();
                AppLog.Write("open link from phone: " + uri.Host);
                LinkOpened?.Invoke(uri.AbsoluteUri);
                return Results.Ok();
            }
            catch (Exception ex) { AppLog.Write("open link failed: " + ex.Message); return Results.Problem("could not open"); }
        });

        // ---------- what the PC is playing (Windows media controls) ----------
        app.MapGet("/api/media", async () =>
        {
            try
            {
                var m = await Services.PcMedia.GetStateAsync();
                return m is null ? Results.Json(new { none = true }) : Results.Json(new
                {
                    none = false, app = m.App, title = m.Title, artist = m.Artist, album = m.Album, playing = m.Playing,
                    canPlayPause = m.CanPlayPause, canNext = m.CanNext, canPrev = m.CanPrevious,
                    position = m.Position, duration = m.Duration, art = m.ArtVersion,
                });
            }
            catch (Exception ex) { AppLog.Write("pc media: state failed: " + ex.Message); return Results.Json(new { none = true }); }
        });

        app.MapGet("/api/media/art", () =>
            Services.PcMedia.Art is { } art ? Results.File(art.Data, art.Type) : Results.NotFound());

        app.MapPost("/api/media", async (HttpContext ctx) =>
        {
            MediaRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<MediaRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            if (req?.Action is not ("playpause" or "next" or "prev")) return Results.BadRequest();
            try { return await Services.PcMedia.CommandAsync(req.Action) ? Results.Ok() : Results.Conflict(); }
            catch (Exception ex) { AppLog.Write("pc media: command failed: " + ex.Message); return Results.Problem("media command failed"); }
        });

        // ---------- PC audio: AirPlayWin output, Windows default output, master volume ----------
        app.MapGet("/api/audio", () =>
        {
            try { return Results.Json(AudioState()); }
            catch (Exception ex) { AppLog.Write("pc audio: state failed: " + ex.Message); return Results.Problem("audio unavailable"); }
        });

        app.MapPost("/api/audio", async (HttpContext ctx) =>
        {
            AudioRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<AudioRequest>(); }
            catch (Exception) { return Results.BadRequest(); }
            if (req is null) return Results.BadRequest();
            try
            {
                var outputs = Services.PcAudio.ListOutputs();
                if (req.Target == "app" && req.Device is { } appDev && AppAudio is not null)
                {
                    if (appDev.Length > 0 && !outputs.Any(o => o.Id == appDev)) return Results.NotFound();
                    AppAudio.SetDevice(appDev);
                }
                else if (req.Target == "system" && req.Device is { } sysDev)
                {
                    if (!outputs.Any(o => o.Id == sysDev)) return Results.NotFound();
                    Services.PcAudio.SetDefaultOutput(sysDev);
                    // AirPlayWin follows the default: reopen its output on the new device right away
                    if (AppAudio is { DeviceId: "" }) AppAudio.SetDevice("");
                }
                if (req.App is { } pid && (req.AppVolume is not null || req.AppMuted is not null)
                    && !Services.PcAudio.SetApp(pid, req.AppVolume is { } av ? (float)(Math.Clamp(av, 0, 100) / 100.0) : null, req.AppMuted))
                    return Results.NotFound();
                if (req.Volume is not null || req.Muted is not null)
                    Services.PcAudio.SetMaster(req.Volume is { } v ? (float)(Math.Clamp(v, 0, 100) / 100.0) : null, req.Muted);
                return Results.Json(AudioState());
            }
            catch (Exception ex)
            {
                AppLog.Write("pc audio: change failed: " + ex.Message);
                return Results.Problem("audio change failed");
            }
        });

        app.MapPost("/api/upload", async (HttpContext ctx) =>
        {
            string raw = ctx.Request.Headers["X-File-Name"].ToString();
            string name = SanitizeFileName(Uri.UnescapeDataString(raw));
            if (name.Length == 0)
            {
                AppLog.Write($"file share: upload rejected from {ctx.Connection.RemoteIpAddress} (missing X-File-Name)");
                return Results.BadRequest("missing X-File-Name");
            }

            string final = UniquePath(name);
            string temp = final + ".part";
            try
            {
                await using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, System.IO.FileShare.None, 1 << 20, useAsync: true))
                {
                    await ctx.Request.Body.CopyToAsync(fs, 1 << 20, ctx.RequestAborted);
                }
                File.Move(temp, final);
            }
            catch
            {
                try { File.Delete(temp); } catch { }
                throw;
            }
            long size = new FileInfo(final).Length;
            AppLog.Write($"file share: received {Path.GetFileName(final)} ({size} bytes)");
            FileReceived?.Invoke(Path.GetFileName(final), size);
            return Results.Json(new { name = Path.GetFileName(final), size });
        });

        return app;
    }

    private object AudioState()
    {
        var outputs = Services.PcAudio.ListOutputs();
        var (volume, muted) = Services.PcAudio.GetMaster();
        return new
        {
            devices = outputs.Select(o => new { id = o.Id, name = o.Name }),
            system = outputs.FirstOrDefault(o => o.IsDefault)?.Id,
            app = AppAudio?.DeviceId,          // null = not controllable, "" = follows Windows
            volume = (int)Math.Round(volume * 100),
            muted,
            apps = Services.PcAudio.ListApps().Select(a => new { id = a.Id, name = a.Name, volume = (int)Math.Round(a.Volume * 100), muted = a.Muted }),
        };
    }

    private sealed record MediaRequest(string? Action);

    private sealed record OpenRequest(string? Url);

    private sealed record WindowRequest(long? Id, string? Action);

    private sealed record TaskRequest(string? Name);

    private sealed record PushKeys(string? P256dh, string? Auth);

    private sealed record PushRequest(string? Endpoint, PushKeys? Keys, string? Device);

    private sealed record DisplayRequest(int? Index, int? Brightness, int? Warm, bool? NightLightSettings);

    private sealed record ActionDto(string? Id, string? Name, string? Icon, string? Kind, string? Target);

    private sealed record QuickRequest(string? Id);

    private static object QuickToJson(Services.QuickSnapshot q) => new
    {
        soundMuted = q.SoundMuted, micAvailable = q.MicAvailable, micMuted = q.MicMuted, awake = q.Awake,
        clip = q.Clip == Services.ClipAvailability.Ready ? "ready" : "needs-setup",
    };

    private sealed record PowerRequest(string? Action, int? Minutes);

    private sealed record AudioRequest(string? Target, string? Device, double? Volume, bool? Muted,
                                       string? App = null, double? AppVolume = null, bool? AppMuted = null);

    // ---------- shared folder ----------

    public IReadOnlyList<SharedFile> ListFiles() =>
        new DirectoryInfo(Folder).EnumerateFiles()
            .Where(f => !f.Name.EndsWith(".part", StringComparison.OrdinalIgnoreCase) && (f.Attributes & FileAttributes.Hidden) == 0)
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => new SharedFile(f.Name, f.Length, f.LastWriteTime))
            .ToList();

    /// <summary>Copies files (e.g. dropped on the window) into the shared folder. Returns names added.</summary>
    public List<string> AddFiles(IEnumerable<string> paths)
    {
        var added = new List<string>();
        foreach (var p in paths.Where(File.Exists))
        {
            string dest = UniquePath(SanitizeFileName(Path.GetFileName(p)));
            File.Copy(p, dest);
            added.Add(Path.GetFileName(dest));
        }
        return added;
    }

    private string? ResolveExisting(string name)
    {
        string clean = SanitizeFileName(name);
        if (clean.Length == 0 || clean != name) return null;   // no path tricks
        string path = Path.Combine(Folder, clean);
        return File.Exists(path) ? path : null;
    }

    private string UniquePath(string name)
    {
        string path = Path.Combine(Folder, name);
        string stem = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name);
        for (int i = 1; File.Exists(path) || File.Exists(path + ".part"); i++)
            path = Path.Combine(Folder, $"{stem} ({i}){ext}");
        return path;
    }

    private static string SanitizeFileName(string name)
    {
        name = Path.GetFileName(name.Replace('\\', '/').Split('/').Last());
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        name = name.Trim().TrimEnd('.');
        return name.Length > 200 ? name[..200] : name;
    }

    private static string GetContentType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".heic" => "image/heic",
        ".webp" => "image/webp",
        ".mp4" or ".m4v" => "video/mp4",
        ".mov" => "video/quicktime",
        ".mp3" => "audio/mpeg",
        ".m4a" => "audio/mp4",
        ".pdf" => "application/pdf",
        ".txt" => "text/plain; charset=utf-8",
        ".zip" => "application/zip",
        _ => "application/octet-stream",
    };

    private sealed record PairRequest(string? Key, string? Code, string? Device);

    private static byte[] Resource(string name) => TryResource(name) ?? throw new InvalidOperationException(name + " resource missing");

    private static byte[]? TryResource(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("AirPlayWin.FileShare." + name);
        if (s is null) return null;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>
    /// Maps a path under /app/ ("js/features/media.js") to its embedded resource ("web.js.features.media.js",
    /// relative to AirPlayWin.FileShare.) and content type. Null for "..", backslashes or an unknown file type.
    /// </summary>
    public static (string Resource, string ContentType)? WebAsset(string? path)
    {
        if (string.IsNullOrEmpty(path) || path.Contains("..") || path.Contains('\\') || path.StartsWith('/')) return null;
        string? type = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "text/javascript; charset=utf-8",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".json" => "application/json; charset=utf-8",
            _ => null,
        };
        return type is null ? null : ("web." + path.Replace('/', '.'), type);
    }

    // pixels of the action-pad icons: drawn at 32 CSS px, sharp on 3x phone screens
    private const int ActionIconSize = 96;

    private static readonly Lazy<string> IndexHtml = new(() =>
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("AirPlayWin.FileShare.web.index.html")
                      ?? throw new InvalidOperationException("web/index.html resource missing");
        using var r = new StreamReader(s);
        return WithAssetVersion(r.ReadToEnd(), Services.UpdateChecker.CurrentVersion.ToString());
    });

    /// <summary>
    /// Adds "?v=&lt;version&gt;" to the page's links to its own files (src="/app/..." and href="/app/..."), so the
    /// service worker's saved copies of one version can never be mixed with another version's files.
    /// </summary>
    public static string WithAssetVersion(string html, string version) =>
        System.Text.RegularExpressions.Regex.Replace(html, "((?:src|href)=\")(/app/[^\"?#]+)\"",
            m => m.Groups[1].Value + m.Groups[2].Value + "?v=" + Uri.EscapeDataString(version) + "\"");

    /// <summary>
    /// Picks the IPv4 address the iPhone can reach: an "up" interface with a default gateway,
    /// skipping virtual adapters (Parsec, Hyper-V, VPNs...).
    /// </summary>
    private static IPAddress? FindLanAddress()
    {
        string[] virtualHints = ["virtual", "parsec", "hyper-v", "vmware", "vbox", "loopback", "tap", "tun", "vpn", "zerotier", "tailscale", "wsl"];
        var candidates =
            from n in NetworkInterface.GetAllNetworkInterfaces()
            where n.OperationalStatus == OperationalStatus.Up
               && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.GigabitEthernet
            let props = n.GetIPProperties()
            where props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))
            let isVirtual = virtualHints.Any(h => n.Description.Contains(h, StringComparison.OrdinalIgnoreCase) || n.Name.Contains(h, StringComparison.OrdinalIgnoreCase))
            from a in props.UnicastAddresses
            where a.Address.AddressFamily == AddressFamily.InterNetwork
            orderby isVirtual
            select a.Address;
        return candidates.FirstOrDefault();
    }

    public async ValueTask DisposeAsync()
    {
        _codeTimer?.Dispose();
        Discovery?.Dispose();
        if (_app is not null)
        {
            try { await _app.StopAsync(TimeSpan.FromSeconds(2)); } catch { }
            await _app.DisposeAsync();
            _app = null;
        }
    }
}
