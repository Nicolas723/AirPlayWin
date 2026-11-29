using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace AirPlayWin.Services;

/// <param name="Version">New version, e.g. "1.2.0".</param>
/// <param name="PageUrl">Release page (for the portable version / manual download).</param>
/// <param name="SetupUrl">Direct URL of AirPlayWin-x.y.z-setup.exe (null if the release has none).</param>
/// <param name="SumsUrl">Direct URL of SHA256SUMS.txt (null if missing: auto-install is then refused).</param>
public sealed record UpdateInfo(string Version, string PageUrl, string? SetupUrl, string? SumsUrl, string? SetupName);

/// <summary>
/// Automatic updates from GitHub Releases:
///  1. <see cref="CheckAsync"/> reads the latest release;
///  2. <see cref="DownloadAsync"/> downloads the installer and verifies it against SHA256SUMS.txt;
///  3. <see cref="LaunchInstaller"/> runs it silently (Inno Setup) and the installer relaunches the app.
/// Only installed copies auto-update; the portable version just links to the release page.
/// </summary>
public static class UpdateChecker
{
    /// <summary>GitHub repository "owner/name" that hosts the releases.</summary>
    public const string Repository = "Nicolas723/AirPlayWin";

    public static Version CurrentVersion
    {
        get
        {
            // AIRPLAYWIN_FAKE_VERSION lets developers exercise the update flow against a real release
            if (Version.TryParse(Environment.GetEnvironmentVariable("AIRPLAYWIN_FAKE_VERSION"), out var fake)) return fake;
            return Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
        }
    }

    /// <summary>True when this copy was installed by the setup (Inno Setup uninstaller next to the exe).</summary>
    public static bool IsInstalledCopy => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    public static string DownloadFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AirPlayWin", "updates");

    private static HttpClient NewClient(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AirPlayWin-Updater");
        return http;
    }

    public static async Task<UpdateInfo?> CheckAsync()
    {
        try
        {
            using var http = NewClient(TimeSpan.FromSeconds(10));
            using var doc = JsonDocument.Parse(await http.GetStringAsync($"https://api.github.com/repos/{Repository}/releases/latest"));
            var root = doc.RootElement;
            string tag = root.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest) || latest <= CurrentVersion) return null;

            string? setupUrl = null, setupName = null, sumsUrl = null;
            foreach (var a in root.GetProperty("assets").EnumerateArray())
            {
                string name = a.GetProperty("name").GetString() ?? "";
                string url = a.GetProperty("browser_download_url").GetString() ?? "";
                if (name.EndsWith("-setup.exe", StringComparison.OrdinalIgnoreCase)) { setupUrl = url; setupName = name; }
                else if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase)) sumsUrl = url;
            }
            return new UpdateInfo(latest.ToString(3), root.GetProperty("html_url").GetString() ?? "", setupUrl, sumsUrl, setupName);
        }
        catch (Exception ex)
        {
            AppLog.Write("update check failed: " + ex.Message);
            return null;
        }
    }

    /// <summary>Downloads the installer and verifies its SHA-256. Returns the local path.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<double>? progress, CancellationToken ct = default)
    {
        if (info.SetupUrl is null || info.SetupName is null) throw new InvalidOperationException("La versión no incluye instalador.");
        if (info.SumsUrl is null) throw new InvalidOperationException("La versión no incluye SHA256SUMS.txt.");

        using var http = NewClient(TimeSpan.FromMinutes(30));
        string sums = await http.GetStringAsync(info.SumsUrl, ct);
        string expected = ParseSum(sums, info.SetupName) ?? throw new InvalidOperationException("No hay suma SHA-256 para " + info.SetupName);

        Directory.CreateDirectory(DownloadFolder);
        string final = Path.Combine(DownloadFolder, info.SetupName);
        if (File.Exists(final) && await HashFileAsync(final, ct) == expected) return final;   // already downloaded

        string part = final + ".part";
        using (var resp = await http.GetAsync(info.SetupUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? -1;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = new FileStream(part, FileMode.Create, FileAccess.Write, System.IO.FileShare.None, 1 << 20, useAsync: true);
            var buf = new byte[1 << 20];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                done += n;
                if (total > 0) progress?.Report((double)done / total);
            }
        }
        string actual = await HashFileAsync(part, ct);
        if (actual != expected)
        {
            File.Delete(part);
            throw new InvalidOperationException("La descarga no coincide con su suma SHA-256: se descartó.");
        }
        File.Move(part, final, overwrite: true);
        // keep only this installer
        foreach (var old in Directory.EnumerateFiles(DownloadFolder, "*-setup.exe").Where(f => !f.Equals(final, StringComparison.OrdinalIgnoreCase)))
            try { File.Delete(old); } catch (IOException) { }
        AppLog.Write($"update {info.Version} downloaded and verified: {final}");
        return final;
    }

    /// <summary>Runs the downloaded installer silently; it relaunches AirPlayWin when done.</summary>
    public static bool LaunchInstaller(string setupPath)
    {
        try
        {
            Process.Start(new ProcessStartInfo(setupPath,
                "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /autoupdate=1")
            { UseShellExecute = true });   // shell execute: Windows shows the UAC prompt for the installer
            AppLog.Write("update installer launched: " + setupPath);
            return true;
        }
        catch (Exception ex)   // e.g. UAC prompt cancelled
        {
            AppLog.Write("update installer not started: " + ex.Message);
            return false;
        }
    }

    /// <summary>Path of an already downloaded, still newer installer (installed at the next start).</summary>
    public static string? PendingInstaller(out string? version)
    {
        version = null;
        try
        {
            if (!Directory.Exists(DownloadFolder)) return null;
            foreach (var f in Directory.EnumerateFiles(DownloadFolder, "AirPlayWin-*-setup.exe"))
            {
                string v = Path.GetFileName(f)["AirPlayWin-".Length..^"-setup.exe".Length];
                if (Version.TryParse(v, out var ver) && ver > CurrentVersion) { version = v; return f; }
                try { File.Delete(f); } catch (IOException) { }   // stale (already installed)
            }
        }
        catch (IOException) { }
        return null;
    }

    private static string? ParseSum(string sums, string fileName)
    {
        foreach (var line in sums.Split('\n'))
        {
            var parts = line.Trim().Split((char[])[' ', '\t'], 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[1].TrimStart('*').Trim().Equals(fileName, StringComparison.OrdinalIgnoreCase))
                return parts[0].ToLowerInvariant();
        }
        return null;
    }

    private static async Task<string> HashFileAsync(string path, CancellationToken ct)
    {
        await using var fs = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).ToLowerInvariant();
    }
}
