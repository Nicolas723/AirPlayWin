using System;
using System.IO;
using AirPlayWin.Services;
using Xunit;

namespace AirPlayWin.Tests;

public class ShellIconsTests
{
    private static QuickAction A(string kind, string target) => new("a", "Nombre", "auto", kind, target);

    private static string Notepad => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "notepad.exe");
    private static string Cmd => Path.Combine(Environment.SystemDirectory, "cmd.exe");
    private static string CalcId => ShellIcons.StoreApps["calc.exe"];
    private static string SettingsId => ShellIcons.StoreApps[ShellIcons.SettingsKey];
    private static readonly Dictionary<string, string> NoSuchApps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["calc.exe"] = "NoSuch.Calculator_0000000000000!App", [ShellIcons.SettingsKey] = "NoSuch.Settings_0000000000000!App",
    };

    [Fact]
    public void ResolveTarget_App_FindsLooseExeNames()
    {
        string? p = ShellIcons.ResolveTarget(A("app", "calc.exe"), NoSuchApps);
        Assert.NotNull(p);
        Assert.True(File.Exists(p), p);
        Assert.EndsWith("calc.exe", p, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResolveTarget_App_KeepsFullPaths() =>
        Assert.Equal(Cmd, ShellIcons.ResolveTarget(A("app", "\"" + Cmd + "\"")), ignoreCase: true);

    [Fact]
    public void ResolveTarget_InBoxStub_IsItsInstalledApp()
    {
        // calc.exe in System32 is a stub with a grey tile: the button shows the Calculator app (installed on Windows 11)
        string? p = ShellIcons.ResolveTarget(A("app", "calc.exe"));
        if (ShellIcons.AppExists(CalcId)) Assert.Equal(@"shell:AppsFolder\" + CalcId, p);
        else Assert.EndsWith("calc.exe", p, StringComparison.OrdinalIgnoreCase);
        // same for a full path to the stub
        string full = Path.Combine(Environment.SystemDirectory, "calc.exe");
        Assert.Equal(p, ShellIcons.ResolveTarget(A("app", full)), ignoreCase: true);
    }

    [Fact]
    public void ResolveTarget_InBoxStub_WithoutItsApp_IsTheExe()
    {
        Assert.False(ShellIcons.AppExists(NoSuchApps["calc.exe"]));
        string? p = ShellIcons.ResolveTarget(A("app", "calc.exe"), NoSuchApps);
        Assert.NotNull(p);
        Assert.True(File.Exists(p), p);
        Assert.EndsWith("calc.exe", p, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AppExists_KnowsInstalledApps()
    {
        Assert.True(ShellIcons.AppExists(SettingsId));   // Settings is part of every Windows 10/11
        Assert.False(ShellIcons.AppExists("NoSuch.App_0000000000000!App"));
    }

    [Fact]
    public void ResolveTarget_App_Missing_IsNull() =>
        Assert.Null(ShellIcons.ResolveTarget(A("app", @"C:\no\such\program-xyz.exe")));

    [Fact]
    public void ResolveTarget_Folder_ExpandsVariables()
    {
        string? p = ShellIcons.ResolveTarget(A("folder", "%USERPROFILE%"));
        Assert.NotNull(p);
        Assert.True(Directory.Exists(p), p);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), p, ignoreCase: true);
    }

    [Fact]
    public void ResolveTarget_Folder_Missing_IsNull() =>
        Assert.Null(ShellIcons.ResolveTarget(A("folder", @"C:\no\such\folder-xyz")));

    [Fact]
    public void ResolveTarget_Url_IsTheDefaultBrowser()
    {
        string? p = ShellIcons.ResolveTarget(A("url", "https://www.youtube.com"));
        Assert.NotNull(p);   // every Windows has a handler for http (Edge at least)
        Assert.True(File.Exists(p), p);
        Assert.EndsWith(".exe", p, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResolveTarget_Settings_IsTheSettingsApp()
    {
        Assert.Equal(@"shell:AppsFolder\" + SettingsId, ShellIcons.ResolveTarget(A("url", "ms-settings:nightlight")));
        // without the app: SystemSettings.exe, or nothing
        string? p = ShellIcons.ResolveTarget(A("url", "ms-settings:"), NoSuchApps);
        if (p is not null) Assert.EndsWith("SystemSettings.exe", p, StringComparison.OrdinalIgnoreCase);
        Assert.Null(ShellIcons.ResolveTarget(A("url", "ftp://example.com")));
    }

    [Theory]
    [InlineData("keys", "ctrl+shift+esc")]
    [InlineData("text", "hola")]
    [InlineData("command", "notepad.exe")]
    public void ResolveTarget_OtherKinds_HaveNoWindowsIcon(string kind, string target) =>
        Assert.Null(ShellIcons.ResolveTarget(A(kind, target)));

    [Fact]
    public void GetPng_Exe_IsA64PixelPngWithTransparency()
    {
        byte[]? png = ShellIcons.GetPng(Notepad);
        Assert.NotNull(png);
        AssertPng(png, 64);
        var px = Decode(png);
        Assert.Contains(px, p => p.A < 255);   // the corners of an icon are transparent
        Assert.Contains(px, p => p.A == 255);  // ... and the icon itself is drawn
    }

    [Fact]
    public void GetPng_OtherSizes()
    {
        AssertPng(ShellIcons.GetPng(Notepad, 32)!, 32);
        AssertPng(ShellIcons.GetPng(Notepad, 96)!, 96);
    }

    [Fact]
    public void GetPng_Folder()
    {
        byte[]? png = ShellIcons.GetPng(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        Assert.NotNull(png);
        AssertPng(png, 64);
    }

    [Fact]
    public void GetPng_InstalledApp_IsItsOwnIcon()
    {
        byte[]? png = ShellIcons.GetPng(@"shell:AppsFolder\" + SettingsId);
        Assert.NotNull(png);
        AssertPng(png, 64);
        var px = Decode(png);
        Assert.Contains(px, p => p.A < 255);
        // (on Windows 11 the Settings app and SystemSettings.exe draw the same gear; the Calculator differs from its stub)
        if (ShellIcons.AppExists(CalcId))
            Assert.NotEqual(Decode(ShellIcons.GetPng(Path.Combine(Environment.SystemDirectory, "calc.exe"))!), Decode(ShellIcons.GetPng(@"shell:AppsFolder\" + CalcId)!));
    }

    [Fact]
    public void GetPng_UnknownApp_IsNull() =>
        Assert.Null(ShellIcons.GetPng(@"shell:AppsFolder\NoSuch.App_0000000000000!App"));

    [Fact]
    public void RunOnSta_RunsOnAnStaThread_AndGivesUpAfterTheTimeout()
    {
        Assert.Equal(System.Threading.ApartmentState.STA,
            ShellIcons.RunOnSta(() => System.Threading.Thread.CurrentThread.GetApartmentState(), System.Threading.ApartmentState.Unknown, TimeSpan.FromSeconds(5)));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        string r = ShellIcons.RunOnSta(() => { System.Threading.Thread.Sleep(3000); return "late"; }, "gave up", TimeSpan.FromMilliseconds(200));
        Assert.Equal("gave up", r);
        Assert.True(sw.ElapsedMilliseconds < 2000, sw.ElapsedMilliseconds.ToString());
    }

    [Fact]
    public async Task RunOnSta_RejectsWorkWhenFourAuxiliaryThreadsAreBusy()
    {
        using var entered = new System.Threading.CountdownEvent(4);
        using var release = new System.Threading.ManualResetEventSlim(false);
        var tasks = Enumerable.Range(0, 4).Select(_ => Task.Run(() => ShellIcons.RunOnSta(() =>
        {
            entered.Signal();
            release.Wait();
            return "finished";
        }, "timeout", TimeSpan.FromSeconds(10)))).ToArray();

        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(5)), "four STA workers did not start");
            bool invoked = false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Assert.Equal("busy", ShellIcons.RunOnSta(() => { invoked = true; return "unexpected"; }, "busy", TimeSpan.FromSeconds(2)));
            Assert.False(invoked);
            Assert.True(sw.Elapsed < TimeSpan.FromSeconds(1), sw.Elapsed.ToString());
        }
        finally { release.Set(); }

        Assert.All(await Task.WhenAll(tasks), result => Assert.Equal("finished", result));
    }

    [Fact]
    public void GetPng_Missing_IsNull()
    {
        Assert.Null(ShellIcons.GetPng(@"C:\no\such\program-xyz.exe"));
        Assert.Null(ShellIcons.GetPng(""));
    }

    [Fact]
    public void GetPng_IsCached()
    {
        byte[]? a = ShellIcons.GetPng(Notepad), b = ShellIcons.GetPng(Notepad);
        Assert.Same(a, b);
    }

    [Fact]
    public void Shortcut_UsesItsTarget()
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string lnk = Path.Combine(dir, "Bloc.lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic sc = shell.CreateShortcut(lnk);
            sc.TargetPath = Cmd;
            sc.Save();
            Assert.Equal(Cmd, ShellIcons.ShortcutTarget(lnk), ignoreCase: true);
            byte[]? png = ShellIcons.GetPng(lnk);
            Assert.NotNull(png);
            AssertPng(png, 64);
            // same picture as the program itself: no shortcut arrow
            Assert.Equal(Decode(ShellIcons.GetPng(Cmd)!), Decode(png));
            Assert.Equal(lnk, ShellIcons.ResolveTarget(A("app", lnk)), ignoreCase: true);
        }
        finally { Directory.Delete(dir, true); }
    }

    // ---------- helpers ----------

    private static void AssertPng(byte[] png, int size)
    {
        Assert.True(png.Length > 24);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
        int w = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
        int h = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];
        Assert.Equal((size, size), (w, h));
    }

    private readonly record struct Px(byte B, byte G, byte R, byte A);

    private static Px[] Decode(byte[] png)
    {
        Px[] result = [];
        var t = new System.Threading.Thread(() =>
        {
            var dec = new System.Windows.Media.Imaging.PngBitmapDecoder(new MemoryStream(png),
                System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            var f = new System.Windows.Media.Imaging.FormatConvertedBitmap(dec.Frames[0], System.Windows.Media.PixelFormats.Bgra32, null, 0);
            var bytes = new byte[f.PixelWidth * f.PixelHeight * 4];
            f.CopyPixels(bytes, f.PixelWidth * 4, 0);
            result = new Px[bytes.Length / 4];
            for (int i = 0; i < result.Length; i++) result[i] = new Px(bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2], bytes[i * 4 + 3]);
        });
        t.SetApartmentState(System.Threading.ApartmentState.STA);
        t.Start();
        t.Join();
        return result;
    }
}
