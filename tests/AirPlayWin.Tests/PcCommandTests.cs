using System;
using System.Linq;
using AirPlayWin.Commands;
using Xunit;

namespace AirPlayWin.Tests;

public class PcCommandTests
{
    [Fact]
    public void Ids_are_unique_and_include_required()
    {
        var ids = PcCommandCatalog.All.Select(c => c.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        foreach (var id in new[] { "sound", "mic", "awake", "clip", "clip-settings", "screenshot", "record",
                     "lock", "fullscreen", "topmost", "settings", "share-folder", "help", "update" })
            Assert.Contains(id, ids);
    }

    [Fact]
    public void Every_command_has_title_glyph_and_keywords()
    {
        foreach (var c in PcCommandCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(c.Title), c.Id);
            Assert.False(string.IsNullOrWhiteSpace(c.Glyph), c.Id);
            Assert.NotEmpty(c.Keywords);
        }
    }

    [Fact]
    public void Normalize_removes_diacritics_and_case()
        => Assert.Equal("microfono silenciado", CommandSearch.Normalize("Micrófono SILENCIADO"));

    [Fact]
    public void Find_mute_matches_sound_and_mic()
    {
        var ids = CommandSearch.Find(PcCommandCatalog.All, "mute").Select(c => c.Id).ToList();
        Assert.Contains("sound", ids);
        Assert.Contains("mic", ids);
    }

    [Fact]
    public void Find_blank_is_empty()
        => Assert.Empty(CommandSearch.Find(PcCommandCatalog.All, "  "));

    [Fact]
    public void Find_unknown_words_does_not_throw()
        => _ = CommandSearch.Find(PcCommandCatalog.All, "apagar pantalla");
}
