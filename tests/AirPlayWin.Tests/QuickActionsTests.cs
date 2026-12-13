using System.IO;
using AirPlayWin.Services;
using Xunit;

namespace AirPlayWin.Tests;

public class QuickActionsTests
{
    private static QuickAction A(string id, string icon) => new(id, "Nombre", icon, "app", "x.exe");

    [Theory]
    [InlineData("download-simple")]
    [InlineData("presentation-chart")]
    [InlineData("calculator")]
    [InlineData("📁")]
    [InlineData("🖥️")]
    public void Clean_KeepsIconNamesAndEmojiWhole(string icon) =>
        Assert.Equal(icon, QuickActions.Clean([A("a", icon)])[0].Icon);

    [Fact]
    public void Clean_CutsIconsAtTheLimit()
    {
        string longIcon = new('x', 50);
        Assert.Equal(QuickActions.MaxIconLength, QuickActions.Clean([A("a", "  " + longIcon)])[0].Icon.Length);
        Assert.True(QuickActions.MaxIconLength >= "presentation-chart".Length);
    }

    [Fact]
    public void Repair_RestoresCutNamesAndStarredDefaults()
    {
        var (list, changed) = QuickActions.Repair([
            A("explorer", "folder"),
            A("downloads", "star"),
            A("taskmgr", "star"),
            A("calc", "star"),
            A("mine", "star"),            // a star someone picked stays
            A("x1", "chart-ba"),
            A("x2", "calculat"),
            A("x3", "presenta"),
            A("x4", "keyboard"),          // 8 characters and a real name: untouched
            A("x5", "📁"),
            A("x6", ""),
        ]);
        Assert.True(changed);
        Assert.Equal(
            ["folder", "download-simple", "chart-bar", "calculator", "star", "chart-bar", "calculator", "presentation-chart", "keyboard", "📁", ""],
            list.Select(a => a.Icon).ToArray());
    }

    [Fact]
    public void Repair_LeavesGoodListsAlone()
    {
        var input = new List<QuickAction> { A("downloads", "download-simple"), A("calc", "🧮"), A("a", "gear") };
        var (list, changed) = QuickActions.Repair(input);
        Assert.False(changed);
        Assert.Equal(input, list);
    }

    [Fact]
    public void Repair_KnowsEveryLongEditorIcon()
    {
        // every icon of the editor longer than the old 8-character limit must be recognised once cut
        string js = File.ReadAllText(Path.Combine(RepoRoot(), "src", "AirPlayWin", "FileShare", "web", "js", "features", "actions.js"));
        var m = System.Text.RegularExpressions.Regex.Match(js, @"const ACTION_ICONS = \[(.*?)\];", System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.True(m.Success);
        var names = System.Text.RegularExpressions.Regex.Matches(m.Groups[1].Value, "'([a-z-]+)'").Select(x => x.Groups[1].Value).ToList();
        Assert.Contains("presentation-chart", names);
        foreach (var n in names.Where(n => n.Length > 8))
        {
            var (list, changed) = QuickActions.Repair([A("a", n[..8])]);
            Assert.True(changed, n);
            Assert.Equal(n, list[0].Icon);
        }
    }

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "src", "AirPlayWin", "AirPlayWin.csproj"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("repo root not found");
    }
}
