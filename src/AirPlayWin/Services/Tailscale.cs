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

    // ---------- optional in-app install ----------

    /// <summary>Official installer (redirects to the current stable version).</summary>
    public const string MsiUrl = "https://pkgs.tailscale.com/stable/tailscale-setup-latest-amd64.msi";

    /// <summary>
    /// Downloads the official MSI, checks its Authenticode signature (trusted chain + signer "Tailscale Inc.")
    /// and installs it (Windows asks for permission). Returns null on success or an error message.
    /// </summary>
    public static async Task<string?> InstallAsync(IProgress<string>? progress, CancellationToken ct = default)
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AirPlayWin", "downloads");
        Directory.CreateDirectory(dir);
        string msi = Path.Combine(dir, "tailscale-setup.msi");
        try
        {
            using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("AirPlayWin");
                using var resp = await http.GetAsync(MsiUrl, System.Net.Http.HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();
                long total = resp.Content.Headers.ContentLength ?? -1;
                await using var src = await resp.Content.ReadAsStreamAsync(ct);
                await using var dst = File.Create(msi);
                var buf = new byte[1 << 16];
                long done = 0; int n, lastPct = -1;
                while ((n = await src.ReadAsync(buf, ct)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n), ct);
                    done += n;
                    int pct = total > 0 ? (int)(done * 100 / total) : -1;
                    if (pct != lastPct) { lastPct = pct; progress?.Report(pct >= 0 ? $"Descargando Tailscale… {pct} %" : "Descargando Tailscale…"); }
                }
            }

            progress?.Report("Comprobando la firma del instalador…");
            if (!Authenticode.IsTrusted(msi, out string signer) || !signer.Contains("Tailscale Inc", StringComparison.OrdinalIgnoreCase))
            {
                AppLog.Write($"tailscale: installer signature rejected (signer '{signer}')");
                return "El instalador descargado no tiene una firma válida de Tailscale: se descartó.";
            }

            progress?.Report("Instalando Tailscale (acepta el permiso de Windows)…");
            // elevate msiexec itself ("runas"): the UAC prompt then appears right away in front. Without it the
            // Windows Installer service asks later from the background, which Windows shows only as a flashing
            // taskbar button (invisible with replacement shells such as Seelen UI)
            using var p = Process.Start(new ProcessStartInfo("msiexec.exe", $"/i \"{msi}\" /passive /norestart") { UseShellExecute = true, Verb = "runas" })!;
            await p.WaitForExitAsync(ct);
            AppLog.Write($"tailscale: msiexec exit {p.ExitCode}");
            return p.ExitCode switch
            {
                0 or 3010 => null,                                   // 3010 = success, restart recommended
                1 or 1602 or 1625 => "No se completó: hay que aceptar el permiso de Windows (UAC). Inténtalo de nuevo.",
                1618 => "Windows ya tiene otra instalación en curso (¿un aviso de permiso abierto detrás de otras ventanas?). Acéptalo o ciérralo y vuelve a intentarlo.",
                _ => $"El instalador terminó con el código {p.ExitCode}.",
            };
        }
        catch (System.ComponentModel.Win32Exception) { return "Instalación cancelada (no se aceptó el permiso de Windows)."; }
        catch (OperationCanceledException) { return "Cancelado."; }
        catch (Exception ex) { AppLog.Write("tailscale install failed: " + ex.Message); return "No se pudo descargar o instalar: " + ex.Message; }
        finally { try { File.Delete(msi); } catch (Exception) { } }
    }

    /// <summary>Starts the sign-in: opens Tailscale's login page in the browser. Returns null or an error.</summary>
    public static async Task<string?> LoginAsync()
    {
        var exe = ExePath;
        if (exe is null) return "Tailscale no está instalado.";
        // the tray app (tailscale-ipn) keeps the connection up and shows the status in the notification area
        string ipn = Path.Combine(Path.GetDirectoryName(exe)!, "tailscale-ipn.exe");
        if (File.Exists(ipn) && Process.GetProcessesByName("tailscale-ipn").Length == 0)
            try { Process.Start(new ProcessStartInfo(ipn) { UseShellExecute = true })?.Dispose(); } catch (Exception) { }

        // "tailscale login" prints the authentication URL and waits until the user signs in
        try
        {
            var p = Process.Start(new ProcessStartInfo(exe, "login --timeout=10m")
            {
                CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            })!;
            var url = new TaskCompletionSource<string?>();
            void Scan(string? line)
            {
                var m = line is null ? null : System.Text.RegularExpressions.Regex.Match(line, @"https://login\.tailscale\.com/\S+");
                if (m is { Success: true }) url.TrySetResult(m.Value);
            }
            p.OutputDataReceived += (_, e) => Scan(e.Data);
            p.ErrorDataReceived += (_, e) => Scan(e.Data);
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            _ = p.WaitForExitAsync().ContinueWith(_ => { url.TrySetResult(null); p.Dispose(); });
            var found = await Task.WhenAny(url.Task, Task.Delay(TimeSpan.FromSeconds(20)));
            string? link = found == url.Task ? url.Task.Result : null;
            if (link is null) return (await GetStatusAsync(0)).Running ? null : "Tailscale no devolvió el enlace de inicio de sesión. Ábrelo desde su icono en la bandeja.";
            AppLinks.Open(link);
            return null;
        }
        catch (Exception ex) { return "No se pudo iniciar sesión: " + ex.Message; }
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
