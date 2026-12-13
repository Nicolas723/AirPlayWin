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

    [Theory]
    [InlineData("  Micrófono---SILENCIADO  ", "microfono silenciado")]
    [InlineData("  foo   bar  ", "foo bar")]
    [InlineData("!@#$%", "")]
    [InlineData(null, "")]
    public void Normalize_folds_accents_symbols_whitespace_and_null(string? input, string expected)
        => Assert.Equal(expected, CommandSearch.Normalize(input));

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
    public void Find_requires_every_query_word()
    {
        var commands = new[]
        {
            new PcCommand("a", "Abrir", "pantalla", "x", ["ventana"], false),
            new PcCommand("b", "Abrir", "otra", "x", ["ventana"], false),
        };
        Assert.Equal(new[] { "a" }, CommandSearch.Find(commands, "abrir pantalla").Select(c => c.Id));
        Assert.Empty(CommandSearch.Find(commands, "abrir inexistente"));
    }

    [Fact]
    public void Find_weights_title_above_keywords_above_subtitle()
    {
        var commands = new[]
        {
            new PcCommand("subtitle", "Uno", "find", "x", [], false),
            new PcCommand("keyword", "Dos", "otra", "x", ["find"], false),
            new PcCommand("title", "Find", "otra", "x", [], false),
        };
        Assert.Equal(new[] { "title", "keyword", "subtitle" }, CommandSearch.Find(commands, "find").Select(c => c.Id));
    }

    [Fact]
    public void Find_breaks_equal_scores_by_normalized_title()
    {
        var commands = new[]
        {
            new PcCommand("z", "Zulu", "", "x", ["find"], false),
            new PcCommand("a", "Alpha", "", "x", ["find"], false),
        };
        Assert.Equal(new[] { "a", "z" }, CommandSearch.Find(commands, "find").Select(c => c.Id));
    }
}
