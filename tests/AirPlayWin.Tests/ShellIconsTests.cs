using System;
using System.IO;
using AirPlayWin.Services;
using Xunit;

namespace AirPlayWin.Tests;

public class ShellIconsTests
{
    private static QuickAction A(string kind, string target) => new("a", "Nombre", "auto", kind, target);

    private static string Notepad => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "notepad.exe");

    [Fact]
    public void ResolveTarget_App_FindsLooseExeNames()
    {
        string? p = ShellIcons.ResolveTarget(A("app", "calc.exe"));
        Assert.NotNull(p);
        Assert.True(File.Exists(p), p);
        Assert.EndsWith("calc.exe", p, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResolveTarget_App_KeepsFullPaths() =>
        Assert.Equal(Notepad, ShellIcons.ResolveTarget(A("app", "\"" + Notepad + "\"")), ignoreCase: true);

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
    public void ResolveTarget_Settings_IsSystemSettingsOrNothing()
    {
        string? p = ShellIcons.ResolveTarget(A("url", "ms-settings:nightlight"));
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
            sc.TargetPath = Notepad;
            sc.Save();
            Assert.Equal(Notepad, ShellIcons.ShortcutTarget(lnk), ignoreCase: true);
            byte[]? png = ShellIcons.GetPng(lnk);
            Assert.NotNull(png);
            AssertPng(png, 64);
            // same picture as the program itself: no shortcut arrow
            Assert.Equal(Decode(ShellIcons.GetPng(Notepad)!), Decode(png));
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
