using System.IO;
using System.Text.Json;
using AirPlayWin.Services;
using Xunit;

namespace AirPlayWin.Tests;

public class QuickStateTests
{
    [Fact]
    public async Task UnknownIdIsNotOk()
    {
        var r = await QuickState.RunAsync("nope");
        Assert.False(r.Ok);
    }

    [Fact]
    public async Task AwakeTwiceRestoresState()
    {
        bool before = QuickState.Snapshot().Awake;
        try
        {
            await QuickState.RunAsync("awake");
            await QuickState.RunAsync("awake");
        }
        finally { KeepAwake.Set(before); }
        Assert.Equal(before, QuickState.Snapshot().Awake);
    }

    [Fact]
    public async Task SoundTwiceRestoresState()
    {
        bool before = QuickState.Snapshot().SoundMuted;
        try
        {
            await QuickState.RunAsync("sound");
            await QuickState.RunAsync("sound");
        }
        finally { PcAudio.SetMaster(null, before); }
        Assert.Equal(before, QuickState.Snapshot().SoundMuted);
    }

    [Fact]
    public void SnapshotSurvivesAPartThatThrows()
    {
        // e.g. no default audio output: PcAudio.GetMaster throws
        var s = QuickState.Snapshot(() => throw new InvalidOperationException("no output"), () => (true, true), () => true, () => ClipAvailability.Ready);
        Assert.Equal(new QuickSnapshot(false, true, true, true, ClipAvailability.Ready), s);

        var all = QuickState.Snapshot(() => throw new Exception("a"), () => throw new Exception("b"), () => throw new Exception("c"), () => throw new Exception("d"));
        Assert.Equal(new QuickSnapshot(false, false, false, false, ClipAvailability.NeedsSetup), all);
    }

    [Fact]
    public void ScreenshotNamesDifferWithinTheSameSecond()
    {
        var t = new DateTime(2026, 12, 13, 10, 30, 0, 120);
        Assert.Equal("Captura 2026-12-13 10.30.00.120.png", QuickState.ScreenshotName(t));
        Assert.NotEqual(QuickState.ScreenshotName(t), QuickState.ScreenshotName(t.AddMilliseconds(5)));
    }

    [Fact]
    public async Task SavingScreenshotNeverOverwritesSameTimestamp()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var when = new DateTime(2026, 12, 13, 10, 30, 0, 120);
            byte[] first = [1, 2, 3], second = [4, 5, 6];
            string a = await QuickState.SaveScreenshotAsync(folder, when, first);
            string b = await QuickState.SaveScreenshotAsync(folder, when, second);
            Assert.NotEqual(a, b);
            Assert.Equal(first, await File.ReadAllBytesAsync(a));
            Assert.Equal(second, await File.ReadAllBytesAsync(b));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void SnapshotSerializesFiveCamelCaseKeys()
    {
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(QuickState.Snapshot(), new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var names = doc.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var k in new[] { "soundMuted", "micAvailable", "micMuted", "awake", "clip" })
            Assert.Contains(k, names);
    }
}
