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
    public void IndexPageIsEmbedded() =>
        Assert.NotNull(App.GetManifestResourceStream("AirPlayWin.FileShare.web.index.html"));
}
