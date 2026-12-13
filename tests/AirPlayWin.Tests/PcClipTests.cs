using System;
using System.IO;
using AirPlayWin.Services;
using Xunit;

namespace AirPlayWin.Tests;

public class PcClipTests
{
    [Theory]
    [InlineData(1, 1, ClipAvailability.Ready)]
    [InlineData(1, 0, ClipAvailability.NeedsSetup)]
    [InlineData(0, 1, ClipAvailability.NeedsSetup)]
    [InlineData(null, null, ClipAvailability.NeedsSetup)]
    public void Evaluate_Flags(int? app, int? hist, ClipAvailability expected) =>
        Assert.Equal(expected, PcClip.Evaluate(app, hist));

    [Fact]
    public void Latest_NewestFirst_AndLimited()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "a.mp4"), "x");
            File.SetLastWriteTime(Path.Combine(dir, "a.mp4"), DateTime.Now.AddMinutes(-5));
            File.WriteAllText(Path.Combine(dir, "b.png"), "x");
            var list = PcClip.Latest(1, [dir]);
            Assert.Single(list);
            Assert.Equal("b.png", list[0].Name);
            Assert.False(list[0].IsVideo);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Latest_MissingFolder_IsIgnored() =>
        Assert.Empty(PcClip.Latest(5, [Path.Combine(Path.GetTempPath(), "nope-" + Guid.NewGuid())]));
}
