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

    // ---------- one-time migration (emoji -> icon names, Windows icon for apps/folders/links) ----------

    private static QuickAction K(string id, string icon, string kind) => new(id, "Nombre", icon, kind, kind == "folder" ? "%USERPROFILE%" : "x");

    [Fact]
    public void Migrate_EmojiBecomeIconNames_AndAppsFoldersLinksUseTheirWindowsIcon()
    {
        var (list, changed) = QuickActions.Migrate([
            K("explorer", "📁", "folder"),
            K("downloads", "⬇️", "folder"),
            K("taskmgr", "📊", "keys"),
            K("snip", "✂️", "keys"),
            K("desktop", "🖥", "keys"),        // without the variation selector
            K("settings", "⚙️", "url"),
            K("calc", "🧮", "app"),
            K("youtube", "▶️", "url"),
            K("t1", "💬", "text"),
            K("c1", "⚡", "command"),
            K("c2", "🦄", "command"),         // an emoji without an icon: the icon of its kind
            K("c3", "", "keys"),
            K("k1", "chart-ba", "keys"),       // cut by the old 8-character limit
            K("k2", "star", "keys"),           // a star someone picked stays
            K("a1", "game-controller", "app"), // before this version an app could not show its own icon
        ]);
        Assert.True(changed);
        Assert.Equal(
            ["auto", "auto", "chart-bar", "scissors", "monitor", "auto", "auto", "auto", "chat-text", "lightning", "lightning", "keyboard", "chart-bar", "star", "auto"],
            list.Select(a => a.Icon).ToArray());
    }

    [Fact]
    public void Migrate_LeavesMigratedListsAlone()
    {
        var input = new List<QuickAction> { K("a", "auto", "app"), K("b", "keyboard", "keys"), K("taskmgr", "chart-bar", "keys") };
        var (list, changed) = QuickActions.Migrate(input);
        Assert.False(changed);
        Assert.Equal(input, list);
    }

    [Fact]
    public void EmojiTable_MatchesThePage()
    {
        string js = File.ReadAllText(Path.Combine(RepoRoot(), "src", "AirPlayWin", "FileShare", "web", "js", "icons.js"));
        var m = System.Text.RegularExpressions.Regex.Match(js, @"const EMOJI_ICONS = \{(.*?)\};", System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.True(m.Success);
        var pairs = System.Text.RegularExpressions.Regex.Matches(m.Groups[1].Value, "'([^']+)': '([a-z-]+)'")
            .ToDictionary(x => x.Groups[1].Value, x => x.Groups[2].Value);
        Assert.NotEmpty(pairs);
        Assert.Equal(pairs.OrderBy(p => p.Key, StringComparer.Ordinal), QuickActions.EmojiIcons.OrderBy(p => p.Key, StringComparer.Ordinal));
    }

    private static string TempFile(out string dir)
    {
        dir = Directory.CreateTempSubdirectory("apw-actions-").FullName;
        return Path.Combine(dir, "actions.json");
    }

    private const string OldFile = """
        [
          { "Id": "explorer", "Name": "Explorador", "Icon": "📁", "Kind": "folder", "Target": "%USERPROFILE%" },
          { "Id": "taskmgr", "Name": "Tareas", "Icon": "📊", "Kind": "keys", "Target": "ctrl+shift+esc" },
          { "Id": "calc", "Name": "Calculadora", "Icon": "🧮", "Kind": "app", "Target": "calc.exe" },
          { "Id": "snip", "Name": "Recorte", "Icon": "✂️", "Kind": "keys", "Target": "win+shift+s" }
        ]
        """;

    [Fact]
    public void Load_MigratesAFileOnce_AndSavesIt()
    {
        string file = TempFile(out string dir);
        try
        {
            File.WriteAllText(file, OldFile);
            var list = QuickActions.Load(file);
            Assert.Equal(["auto", "chart-bar", "auto", "scissors"], list.Select(a => a.Icon).ToArray());

            // saved: still a plain array (older AirPlayWin versions read it), with the icon names
            string saved = File.ReadAllText(file);
            Assert.StartsWith("[", saved.TrimStart());
            Assert.DoesNotContain("📊", saved);
            Assert.Contains("\"chart-bar\"", saved);
            Assert.True(File.Exists(QuickActions.MarkerPath(file)));

            // after that, a star someone picks for Tareas stays, and so does a later emoji (it is drawn as an icon)
            QuickActions.Save([.. list.Select(a => a.Id == "taskmgr" ? a with { Icon = "star" } : a.Id == "snip" ? a with { Icon = "✂️" } : a)], file);
            Assert.Equal(["auto", "star", "auto", "✂️"], QuickActions.Load(file).Select(a => a.Icon).ToArray());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Save_MarksTheFile_SoAPickedIconIsNeverMigrated()
    {
        string file = TempFile(out string dir);
        try
        {
            QuickActions.Save([K("calc", "star", "app"), K("taskmgr", "star", "keys")], file);
            Assert.True(File.Exists(QuickActions.MarkerPath(file)));
            Assert.Equal(["star", "star"], QuickActions.Load(file).Select(a => a.Icon).ToArray());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Load_MissingFile_GivesDefaultsWithoutEmoji()
    {
        string file = TempFile(out string dir);
        try
        {
            var list = QuickActions.Load(file);
            Assert.Contains(list, a => a.Id == "calc" && a.Icon == "auto");
            Assert.Contains(list, a => a.Id == "taskmgr" && a.Icon == "chart-bar");
            Assert.All(list, a => Assert.Matches("^[a-z-]+$", a.Icon));
            Assert.False(File.Exists(file));   // nothing written just by reading
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Load_BrokenFile_GivesDefaults()
    {
        string file = TempFile(out string dir);
        try
        {
            File.WriteAllText(file, "{ not json");
            Assert.NotEmpty(QuickActions.Load(file));
        }
        finally { Directory.Delete(dir, true); }
    }

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "src", "AirPlayWin", "AirPlayWin.csproj"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("repo root not found");
    }
}
