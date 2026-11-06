using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace AirPlayWin.Services;

public sealed record UpdateInfo(string Version, string Url);

/// <summary>
/// Checks GitHub Releases for a newer version. Set <see cref="Repository"/> ("owner/repo")
/// once the project is published; while it is empty no request is made.
/// </summary>
public static class UpdateChecker
{
    /// <summary>GitHub repository "owner/name" that hosts the releases (fill in when publishing).</summary>
    public const string Repository = "Nicolas723/AirPlayWin";

    public static Version CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);

    public static async Task<UpdateInfo?> CheckAsync()
    {
        if (string.IsNullOrWhiteSpace(Repository)) return null;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("AirPlayWin-UpdateCheck");
            using var doc = JsonDocument.Parse(await http.GetStringAsync($"https://api.github.com/repos/{Repository}/releases/latest"));
            string tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
            string url = doc.RootElement.GetProperty("html_url").GetString() ?? "";
            if (Version.TryParse(tag.TrimStart('v', 'V'), out var latest) && latest > CurrentVersion)
                return new UpdateInfo(latest.ToString(), url);
        }
        catch (Exception ex)
        {
            AppLog.Write("update check failed: " + ex.Message);
        }
        return null;
    }
}
