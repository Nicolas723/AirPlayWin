using System.Diagnostics;
using System.Text.Json;

namespace AirPlayWin.Services;

/// <param name="Installed">tailscale.exe found.</param>
/// <param name="State">BackendState: "Running", "NeedsLogin", "Stopped", … ("" if unknown).</param>
/// <param name="DnsName">MagicDNS name of this PC ("nykz.tail1234.ts.net"), null if unavailable.</param>
/// <param name="Ipv4">Tailscale IPv4 (100.x.y.z), null if not connected.</param>
/// <param name="HttpsAvailable">HTTPS certificates are enabled for the tailnet (needed for "serve").</param>
/// <param name="HttpsServing">"tailscale serve" already publishes AirPlayWin over HTTPS.</param>
public sealed record TailscaleStatus(bool Installed, string State, string? DnsName, string? Ipv4, bool HttpsAvailable, bool HttpsServing)
{
    public bool Running => State == "Running" && Ipv4 is not null;

    /// <summary>Best address for the phone: HTTPS name when served, else the Tailscale IP and AirPlayWin's port.</summary>
    public string? BaseUrl(int port) =>
        !Running ? null : HttpsServing && DnsName is not null ? $"https://{DnsName}" : $"http://{Ipv4}:{port}";
}

/// <summary>
/// Remote access through Tailscale (a private WireGuard network between the user's own devices):
/// nothing is exposed to the internet. AirPlayWin's web server already listens on all interfaces, so
/// the phone reaches it at the PC's Tailscale IP; optionally "tailscale serve" adds an HTTPS name
/// (needed by the browser for push notifications and the async clipboard).
/// </summary>
public static class Tailscale
{
    public const string DownloadUrl = "https://tailscale.com/download/windows";

    public static string? ExePath
    {
        get
        {
            foreach (var dir in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                string p = Path.Combine(Environment.GetFolderPath(dir), "Tailscale", "tailscale.exe");
                if (File.Exists(p)) return p;
            }
            return null;
        }
    }

    public static async Task<TailscaleStatus> GetStatusAsync(int port)
    {
        if (ExePath is null) return new TailscaleStatus(false, "", null, null, false, false);
        var (code, json) = await RunAsync("status --json");
        if (code != 0 || json.Length == 0) return new TailscaleStatus(true, "", null, null, false, false);
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string state = root.TryGetProperty("BackendState", out var bs) ? bs.GetString() ?? "" : "";
            string? dns = null, ip = null;
            if (root.TryGetProperty("Self", out var self))
            {
                if (self.TryGetProperty("DNSName", out var d)) dns = d.GetString()?.TrimEnd('.');
                if (self.TryGetProperty("TailscaleIPs", out var ips) && ips.ValueKind == JsonValueKind.Array)
                    ip = ips.EnumerateArray().Select(x => x.GetString()).FirstOrDefault(x => x is not null && !x.Contains(':'));
            }
            bool https = root.TryGetProperty("CertDomains", out var cd) && cd.ValueKind == JsonValueKind.Array && cd.GetArrayLength() > 0;
            bool serving = https && await IsServingAsync(port);
            return new TailscaleStatus(true, state, string.IsNullOrEmpty(dns) ? null : dns, ip, https, serving);
        }
        catch (JsonException) { return new TailscaleStatus(true, "", null, null, false, false); }
    }

    /// <summary>Publishes AirPlayWin at https://&lt;pc&gt;.&lt;tailnet&gt;.ts.net (tailnet only). Returns (ok, message).</summary>
    public static async Task<(bool Ok, string Message)> EnableHttpsAsync(int port)
    {
        var (code, output) = await RunAsync($"serve --bg --https=443 http://127.0.0.1:{port}", TimeSpan.FromSeconds(30));
        AppLog.Write($"tailscale serve on: exit {code}: {Trim(output)}");
        return (code == 0, output.Trim());
    }

    public static async Task<(bool Ok, string Message)> DisableHttpsAsync()
    {
        var (code, output) = await RunAsync("serve --https=443 off", TimeSpan.FromSeconds(15));
        AppLog.Write($"tailscale serve off: exit {code}: {Trim(output)}");
        return (code == 0, output.Trim());
    }

    private static async Task<bool> IsServingAsync(int port)
    {
        var (code, json) = await RunAsync("serve status --json");
        if (code != 0) return false;
        // e.g. {"TCP":{"443":{"HTTPS":true}},"Web":{"pc.tailnet.ts.net:443":{"Handlers":{"/":{"Proxy":"http://127.0.0.1:8090"}}}}}
        return json.Contains($"127.0.0.1:{port}\"", StringComparison.Ordinal) || json.Contains($"localhost:{port}\"", StringComparison.Ordinal);
    }

    private static string Trim(string s) => s.Length > 300 ? s[..300] + "…" : s.Replace('\n', ' ');

    private static async Task<(int Code, string Output)> RunAsync(string args, TimeSpan? timeout = null)
    {
        var exe = ExePath;
        if (exe is null) return (-1, "");
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, args)
            {
                CreateNoWindow = true, UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true,
            })!;
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            using var cts = new CancellationTokenSource(timeout ?? TimeSpan.FromSeconds(8));
            try { await p.WaitForExitAsync(cts.Token); }
            catch (OperationCanceledException)
            {
                try { p.Kill(); } catch (Exception) { }
                return (-2, "La orden de Tailscale tardó demasiado.");
            }
            return (p.ExitCode, (await stdout) + (await stderr));
        }
        catch (Exception ex) { return (-1, ex.Message); }
    }
}
