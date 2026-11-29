using System.Diagnostics;

namespace AirPlayWin.Services;

/// <summary>Project links (help, repository, issues) and a safe way to open them.</summary>
public static class AppLinks
{
    public const string Repository = "https://github.com/Nicolas723/AirPlayWin";
    public const string Help = Repository + "/blob/main/docs/AYUDA.md";
    public const string Issues = Repository + "/issues";

    public static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { AppLog.Write($"cannot open {url}: {ex.Message}"); }
    }
}
