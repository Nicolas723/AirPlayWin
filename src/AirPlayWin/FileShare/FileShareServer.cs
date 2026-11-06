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

/// <summary>
/// LAN web server for exchanging files with the iPhone through Safari.
/// One shared folder: uploads land there, and everything in it can be downloaded.
/// Access requires a random per-session key (in the QR URL, then kept in a cookie).
/// </summary>
public sealed class FileShareServer : IAsyncDisposable
{
    private const string CookieName = "apw_key";
    private readonly string _key = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
    private WebApplication? _app;

    public string Folder { get; }
    /// <summary>Receiver name shown on the web page ("Conectado a ...").</summary>
    public string DisplayName { get; }
    public int Port { get; private set; }
    public IPAddress? Address { get; private set; }

    /// <summary>URL to put in the QR code (includes the access key).</summary>
    public string? Url => Address is null ? null : $"http://{Address}:{Port}/?k={_key}";

    /// <summary>Raised (on a server thread) when a file upload completes: (file name, size).</summary>
    public event Action<string, long>? FileReceived;

    /// <summary>Reads the PC clipboard text (set by the UI; must marshal to the UI thread).</summary>
    public Func<Task<string?>>? GetPcClipboard { get; set; }
    /// <summary>Raised (on a server thread) when the iPhone sends text for the PC clipboard.</summary>
    public event Action<string>? ClipboardReceived;

    public FileShareServer(string folder, string displayName)
    {
        Folder = folder;
        DisplayName = displayName;
        Directory.CreateDirectory(folder);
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

        app.Use(async (ctx, next) =>
        {
            // auth: key from the QR (?k=) is stored in a cookie for later requests
            string? k = ctx.Request.Query["k"];
            if (k == _key)
            {
                ctx.Response.Cookies.Append(CookieName, _key, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, MaxAge = TimeSpan.FromDays(1) });
            }
            else if (ctx.Request.Cookies[CookieName] != _key)
            {
                ctx.Response.StatusCode = 403;
                ctx.Response.ContentType = "text/html; charset=utf-8";
                await ctx.Response.WriteAsync("<meta name=viewport content='width=device-width'><body style='font-family:system-ui;padding:2em'>" +
                                              "<h2>Acceso no autorizado</h2><p>Escanea de nuevo el código QR que aparece en AirPlayWin.</p>");
                return;
            }
            ctx.Response.Headers["Cache-Control"] = "no-store";
            await next();
        });

        app.MapGet("/", () => Results.Content(IndexHtml.Value, "text/html; charset=utf-8"));

        app.MapGet("/api/info", () => Results.Json(new { name = DisplayName, machine = Environment.MachineName }));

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

        app.MapPost("/api/upload", async (HttpContext ctx) =>
        {
            string raw = ctx.Request.Headers["X-File-Name"].ToString();
            string name = SanitizeFileName(Uri.UnescapeDataString(raw));
            if (name.Length == 0) return Results.BadRequest("missing X-File-Name");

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

    private static readonly Lazy<string> IndexHtml = new(() =>
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("AirPlayWin.FileShare.index.html")
                      ?? throw new InvalidOperationException("index.html resource missing");
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    });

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
        if (_app is not null)
        {
            try { await _app.StopAsync(TimeSpan.FromSeconds(2)); } catch { }
            await _app.DisposeAsync();
            _app = null;
        }
    }
}
