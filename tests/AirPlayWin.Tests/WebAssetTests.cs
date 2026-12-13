using System.IO;
using System.Reflection;
using AirPlayWin.FileShare;
using Xunit;

namespace AirPlayWin.Tests;

public class WebAssetTests
{
    private static readonly Assembly App = typeof(FileShareServer).Assembly;

    [Theory]
    [InlineData("app.css", "web.app.css", "text/css; charset=utf-8")]
    [InlineData("js/core.js", "web.js.core.js", "text/javascript; charset=utf-8")]
    [InlineData("js/features/media.js", "web.js.features.media.js", "text/javascript; charset=utf-8")]
    public void MapsPathToEmbeddedResource(string path, string resource, string type)
    {
        var a = FileShareServer.WebAsset(path);
        Assert.NotNull(a);
        Assert.Equal(resource, a.Value.Resource);
        Assert.Equal(type, a.Value.ContentType);
        Assert.NotNull(App.GetManifestResourceStream("AirPlayWin.FileShare." + resource));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("../sw.js")]
    [InlineData("js/../../FileShareServer.cs")]
    [InlineData("js\\core.js")]
    [InlineData("/js/core.js")]
    [InlineData("js/core.exe")]
    public void RejectsBadPaths(string? path) => Assert.Null(FileShareServer.WebAsset(path));

    [Fact]
    public void AssetLinksGetTheVersion()
    {
        string html = "<link rel=\"stylesheet\" href=\"/app/app.css\"><script src=\"/app/js/core.js\"></script>" +
                      "<a href=\"https://apps.apple.com/app/tailscale/id1\"></a><link rel=\"icon\" href=\"/icon-180.png\">";
        string v = FileShareServer.WithAssetVersion(html, "1.5.0.0");
        Assert.Contains("href=\"/app/app.css?v=1.5.0.0\"", v);
        Assert.Contains("src=\"/app/js/core.js?v=1.5.0.0\"", v);
        Assert.Contains("href=\"https://apps.apple.com/app/tailscale/id1\"", v);
        Assert.Contains("href=\"/icon-180.png\"", v);
        Assert.Equal(v, FileShareServer.WithAssetVersion(v, "1.5.0.0"));   // already versioned links are left alone
    }

    [Fact]
    public void EveryAppLinkOfTheRealPageIsVersioned()
    {
        using var s = App.GetManifestResourceStream("AirPlayWin.FileShare.web.index.html")!;
        string v = FileShareServer.WithAssetVersion(new StreamReader(s).ReadToEnd(), "2.0.0");
        var links = System.Text.RegularExpressions.Regex.Matches(v, "(?:src|href)=\"(/app/[^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.True(links.Count > 20);
        Assert.All(links, l => Assert.EndsWith("?v=2.0.0", l));
    }

    [Fact]
    public void IndexPageIsEmbedded() =>
        Assert.NotNull(App.GetManifestResourceStream("AirPlayWin.FileShare.web.index.html"));
}
