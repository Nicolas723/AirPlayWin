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
    public void SnapshotSerializesFiveCamelCaseKeys()
    {
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(QuickState.Snapshot(), new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var names = doc.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var k in new[] { "soundMuted", "micAvailable", "micMuted", "awake", "clip" })
            Assert.Contains(k, names);
    }
}
