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
    public void SaveClip_ReportsWhatHappened()
    {
        string? pressed = null;
        Assert.Equal(ClipRequest.Sent, PcClip.SaveClip(() => ClipAvailability.Ready, k => { pressed = k; return true; }));
        Assert.Equal("win+alt+g", pressed);
        Assert.Equal(ClipRequest.KeysFailed, PcClip.SaveClip(() => ClipAvailability.Ready, _ => false));
        pressed = null;
        Assert.Equal(ClipRequest.NeedsSetup, PcClip.SaveClip(() => ClipAvailability.NeedsSetup, k => { pressed = k; return true; }));
        Assert.Null(pressed);   // nothing pressed when the Game Bar isn't set up
    }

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

    [Fact]
    public void Watch_SwitchesToCaptures_WhenCreatedLater()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            using var got = new System.Threading.ManualResetEventSlim();
            string? name = null;
            using var w = PcClip.Watch(root, c => { name = c.Name; got.Set(); });
            File.WriteAllText(Path.Combine(root, "unrelated.mp4"), "x");     // no debe disparar
            var cap = Path.Combine(root, "Captures");
            Directory.CreateDirectory(cap);
            System.Threading.Thread.Sleep(500);                               // deja que se enganche el watcher
            File.WriteAllText(Path.Combine(cap, "clip.mp4"), "video");
            Assert.True(got.Wait(TimeSpan.FromSeconds(15)));
            Assert.Equal("clip.mp4", name);
        }
        finally { Directory.Delete(root, true); }
    }
}
