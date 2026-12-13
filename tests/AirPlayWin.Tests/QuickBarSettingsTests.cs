using System.Collections.Generic;
using System.Linq;
using AirPlayWin.Commands;
using AirPlayWin.Services;
using Xunit;

namespace AirPlayWin.Tests;

public class QuickBarSettingsTests
{
    private static readonly string[] Defaults = { "sound", "mic", "clip", "screenshot", "record" };
    private static readonly IReadOnlySet<string> Known = PcCommandCatalog.All.Select(c => c.Id).ToHashSet();

    [Fact]
    public void Default_ids_are_the_five_from_the_design_and_exist_in_the_catalog()
    {
        Assert.Equal(Defaults, QuickBarIds.Default);
        Assert.All(QuickBarIds.Default, id => Assert.Contains(id, Known));
    }

    [Fact]
    public void Sanitize_drops_unknown_and_duplicate_ids()
        => Assert.Equal(new[] { "sound" }, QuickBarIds.Sanitize(new[] { "sound", "nope", "sound" }, Known));

    [Fact]
    public void Sanitize_caps_the_list_at_Max()
    {
        var many = Known.Take(QuickBarIds.Max + 4).ToList();
        var result = QuickBarIds.Sanitize(many, Known);
        Assert.Equal(QuickBarIds.Max, result.Count);
        Assert.Equal(many.Take(QuickBarIds.Max), result);
    }

    [Fact]
    public void Sanitize_keeps_the_order_of_known_ids()
        => Assert.Equal(new[] { "lock", "mic", "awake" }, QuickBarIds.Sanitize(new[] { "lock", "mic", "awake", "mic" }, Known));

    [Fact]
    public void Sanitize_null_gives_the_defaults()
        => Assert.Equal(Defaults, QuickBarIds.Sanitize(null, Known));

    [Fact]
    public void Sanitize_empty_gives_the_defaults()
        => Assert.Equal(Defaults, QuickBarIds.Sanitize(new string[0], Known));

    [Fact]
    public void Sanitize_only_unknown_or_blank_gives_the_defaults()
        => Assert.Equal(Defaults, QuickBarIds.Sanitize(new[] { "nope", "", null! }, Known));

    [Fact]
    public void Sanitize_returns_a_new_list_each_time()
    {
        var a = QuickBarIds.Sanitize(null, Known);
        a.Add("lock");
        Assert.Equal(Defaults, QuickBarIds.Sanitize(null, Known));
        Assert.Equal(Defaults, QuickBarIds.Default);
    }

    [Fact]
    public void Old_settings_json_without_PcQuickBar_loads_the_defaults()
    {
        var s = AppSettings.FromJson("{ \"ReceiverName\": \"Salon\", \"Volume\": 0.5 }");
        Assert.Equal("Salon", s.ReceiverName);
        Assert.Equal(Defaults, s.PcQuickBar);
    }

    [Fact]
    public void Settings_json_with_null_PcQuickBar_loads_the_defaults()
        => Assert.Equal(Defaults, AppSettings.FromJson("{ \"PcQuickBar\": null }").PcQuickBar);

    [Fact]
    public void Settings_json_with_empty_PcQuickBar_loads_the_defaults()
        => Assert.Equal(Defaults, AppSettings.FromJson("{ \"PcQuickBar\": [] }").PcQuickBar);

    [Fact]
    public void Settings_json_PcQuickBar_is_sanitized()
        => Assert.Equal(new[] { "lock", "mic" }, AppSettings.FromJson("{ \"PcQuickBar\": [\"lock\", \"nope\", \"mic\", \"lock\"] }").PcQuickBar);

    [Fact]
    public void Corrupt_settings_json_loads_the_defaults()
        => Assert.Equal(Defaults, AppSettings.FromJson("{ not json").PcQuickBar);

    [Fact]
    public void New_settings_have_the_default_bar()
        => Assert.Equal(Defaults, new AppSettings().PcQuickBar);
}

public class QuickItemStateTests
{
    private static QuickSnapshot Snap(bool soundMuted = false, bool micAvailable = true, bool micMuted = false, bool awake = false,
                                      ClipAvailability clip = ClipAvailability.Ready)
        => new(soundMuted, micAvailable, micMuted, awake, clip);

    private static readonly PcWindowState Idle = new(Mirroring: false, Recording: false, Fullscreen: false, Topmost: false);

    [Fact]
    public void Muted_sound_says_so_in_text_with_a_struck_glyph_and_alert_tone()
    {
        var on = QuickItemStates.Describe("sound", Snap(), Idle);
        var off = QuickItemStates.Describe("sound", Snap(soundMuted: true), Idle);
        Assert.Equal("Silenciado", off.Text);
        Assert.Equal(QuickTone.Alert, off.Tone);
        Assert.NotEqual(on.Glyph, off.Glyph);
        Assert.Equal(QuickTone.Normal, on.Tone);
        Assert.NotEqual(on.Text, off.Text);
    }

    [Fact]
    public void Muted_mic_says_so_and_missing_mic_is_told_apart()
    {
        var muted = QuickItemStates.Describe("mic", Snap(micMuted: true), Idle);
        Assert.Equal("Silenciado", muted.Text);
        Assert.Equal(QuickTone.Alert, muted.Tone);
        Assert.NotEqual(QuickItemStates.Describe("mic", Snap(), Idle).Glyph, muted.Glyph);
        Assert.Equal("Sin micrófono", QuickItemStates.Describe("mic", Snap(micAvailable: false), Idle).Text);
    }

    [Fact]
    public void Recording_is_alert_with_text()
    {
        var rec = QuickItemStates.Describe("record", Snap(), Idle with { Mirroring = true, Recording = true });
        Assert.Equal(QuickTone.Alert, rec.Tone);
        Assert.StartsWith("Grabando", rec.Text);
        Assert.Equal(QuickTone.Normal, QuickItemStates.Describe("record", Snap(), Idle with { Mirroring = true }).Tone);
    }

    [Fact]
    public void Clip_that_needs_setup_is_a_warning()
        => Assert.Equal(QuickTone.Warning, QuickItemStates.Describe("clip", Snap(clip: ClipAvailability.NeedsSetup), Idle).Tone);

    [Fact]
    public void Every_catalog_command_has_a_state_text()
    {
        foreach (var c in PcCommandCatalog.All)
        {
            var s = QuickItemStates.Describe(c.Id, Snap(), Idle);
            Assert.False(string.IsNullOrWhiteSpace(s.Text), c.Id);
            Assert.False(string.IsNullOrWhiteSpace(s.Glyph), c.Id);
        }
    }
}
