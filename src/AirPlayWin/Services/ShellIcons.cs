using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AirPlayWin.Services;

/// <summary>
/// The Windows icon of what an action-pad button opens (program, folder, default browser), as a PNG with
/// transparency, for the phone's Stream-Deck-style pad.
/// </summary>
public static class ShellIcons
{
    /// <summary>Key of <see cref="StoreApps"/> for ms-settings: links.</summary>
    public const string SettingsKey = "ms-settings:";

    /// <summary>
    /// In-box programs whose exe in the Windows folder is only a stub with an old icon (calc.exe: a grey tile), by
    /// the app id (AUMID) of the app they open, and the Settings app for ms-settings:.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> StoreApps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["calc.exe"] = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
        ["notepad.exe"] = "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App",
        ["mspaint.exe"] = "Microsoft.Paint_8wekyb3d8bbwe!App",
        ["snippingtool.exe"] = "Microsoft.ScreenSketch_8wekyb3d8bbwe!App",
        [SettingsKey] = "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel",
    };

    /// <summary>Shell parsing name of an installed app: shell:AppsFolder\&lt;AUMID&gt;.</summary>
    public static string AppsFolderItem(string appId) => @"shell:AppsFolder\" + appId;

    /// <summary>
    /// The file, folder or app whose icon the button shows: "app" → the program (loose names such as calc.exe are
    /// looked up like Windows does; an in-box stub → its app in shell:AppsFolder when installed), "folder" → the
    /// folder, "url" → the default browser (ms-settings: → the Settings app, else SystemSettings.exe); shortcuts,
    /// text and commands have none. Null when there is nothing to show.
    /// </summary>
    public static string? ResolveTarget(QuickAction a) => ResolveTarget(a, StoreApps);

    /// <summary><see cref="ResolveTarget(QuickAction)"/> with another table of in-box apps (tests).</summary>
    public static string? ResolveTarget(QuickAction a, IReadOnlyDictionary<string, string> storeApps)
    {
        try
        {
            string target = Environment.ExpandEnvironmentVariables((a.Target ?? "").Trim().Trim('"').Trim());
            if (target.Length == 0) return null;
            switch (a.Kind)
            {
                case "app":
                    string? exe = FindProgram(target);
                    return exe is null ? null : StoreAppFor(exe, storeApps) ?? exe;
                case "folder":
                    return Directory.Exists(target) ? Path.GetFullPath(target) : null;
                case "url":
                    if (!Uri.TryCreate(target, UriKind.Absolute, out var uri)) return null;
                    if (uri.Scheme == "ms-settings")
                    {
                        if (storeApps.TryGetValue(SettingsKey, out var id) && AppExists(id)) return AppsFolderItem(id);
                        string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "ImmersiveControlPanel", "SystemSettings.exe");
                        return File.Exists(settings) ? settings : null;
                    }
                    return uri.Scheme is "http" or "https" ? DefaultBrowser() : null;
                default:
                    return null;
            }
        }
        catch (Exception ex)
        {
            AppLog.Write("shell icon: resolve failed: " + ex.Message);
            return null;
        }
    }

    // The app an in-box stub (an exe directly in the Windows folder or System32) opens, if it is installed.
    private static string? StoreAppFor(string exe, IReadOnlyDictionary<string, string> storeApps)
    {
        string? dir = Path.GetDirectoryName(exe);
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        bool inWindows = string.Equals(dir, win, StringComparison.OrdinalIgnoreCase)
                         || string.Equals(dir, Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase)
                         || string.Equals(dir, Path.Combine(win, "SysWOW64"), StringComparison.OrdinalIgnoreCase);
        if (!inWindows || !storeApps.TryGetValue(Path.GetFileName(exe), out var id)) return null;
        return AppExists(id) ? AppsFolderItem(id) : null;
    }

    // whether shell:AppsFolder\<id> exists, remembered for a few minutes (apps get installed and removed)
    private static readonly ConcurrentDictionary<string, (bool Exists, DateTime At, bool Short)> _apps = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the app with this AUMID is installed (shell:AppsFolder knows it).</summary>
    public static bool AppExists(string appId)
    {
        if (_apps.TryGetValue(appId, out var known)
            && DateTime.UtcNow - known.At < (known.Short ? NegativeCacheTtl : TimeSpan.FromMinutes(5))) return known.Exists;
        var result = RunOnStaDetailed(() =>
        {
            Guid iid = typeof(IShellItemImageFactory).GUID;
            int hr = SHCreateItemFromParsingName(AppsFolderItem(appId), IntPtr.Zero, ref iid, out var item);
            if (item is not null) Marshal.ReleaseComObject(item);
            return hr == 0 && item is not null;
        }, StaTimeout);
        if (result.Status == StaStatus.Saturated) return false;
        bool exists = result.Status == StaStatus.Completed && result.Value;
        _apps[appId] = (exists, DateTime.UtcNow, result.Status == StaStatus.TimedOut);
        return exists;
    }

    // A full path, or a name that ShellExecute would find: System32 / Windows, the PATH, or "App Paths" in the registry.
    private static string? FindProgram(string target)
    {
        if (Path.IsPathFullyQualified(target)) return File.Exists(target) ? target : null;
        if (target.IndexOfAny(['\\', '/']) >= 0) return null;   // relative paths depend on the working folder: no
        string name = Path.HasExtension(target) ? target : target + ".exe";
        var dirs = new List<string>
        {
            Environment.SystemDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        };
        dirs.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        foreach (var d in dirs)
        {
            try
            {
                string p = Path.Combine(Environment.ExpandEnvironmentVariables(d.Trim('"')), name);
                if (Path.IsPathFullyQualified(p) && File.Exists(p)) return p;
            }
            catch (ArgumentException) { }
        }
        foreach (var root in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
        {
            try
            {
                using var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + name);
                if (key?.GetValue(null) is string p)
                {
                    p = Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'));
                    if (Path.IsPathFullyQualified(p) && File.Exists(p)) return p;
                }
            }
            catch (Exception) { }
        }
        return null;
    }

    private static string? DefaultBrowser()
    {
        uint len = 1024;
        var sb = new StringBuilder((int)len);
        int hr = AssocQueryString(0 /* ASSOCF_NONE */, 2 /* ASSOCSTR_EXECUTABLE */, "http", "open", sb, ref len);
        if (hr != 0) return null;
        string p = sb.ToString();
        return File.Exists(p) ? p : null;
    }

    private sealed record IconCacheEntry(byte[]? Png, DateTime ExpiresAt);
    private static readonly ConcurrentDictionary<string, IconCacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan NegativeCacheTtl = TimeSpan.FromSeconds(60);

    /// <summary>
    /// The Windows icon of a file, folder, shortcut (a shortcut shows its target's icon, so without the arrow,
    /// unless it has an icon of its own) or installed app (<see cref="AppsFolderItem"/>) as a
    /// <paramref name="size"/>×<paramref name="size"/> PNG with transparency; null if it doesn't exist or the icon
    /// can't be read (or takes too long). Pictures are kept in memory by path, size and modification time;
    /// success is held until the source changes, while failures are retried after a short cooldown.
    /// </summary>
    public static byte[]? GetPng(string path, int size = 64)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            size = Math.Clamp(size, 16, 256);
            string key, source = path;
            if (path.StartsWith(@"shell:AppsFolder\", StringComparison.OrdinalIgnoreCase))
                key = $"{size}|app|{path}";   // no file to date: the package's icon only changes with an update
            else
            {
                if (!Path.IsPathFullyQualified(path)) return null;
                bool isDir = Directory.Exists(path);
                if (!isDir && !File.Exists(path)) return null;
                DateTime stamp = isDir ? Directory.GetLastWriteTimeUtc(path) : File.GetLastWriteTimeUtc(path);
                key = $"{size}|{stamp.Ticks}|{path}";
                if (TryGetCached(key, out var cached)) return cached;
                if (!isDir && path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    string? t = ShortcutTarget(path);
                    if (t is not null && (File.Exists(t) || Directory.Exists(t))) source = StoreAppFor(t, StoreApps) ?? t;
                }
            }
            if (TryGetCached(key, out var hit)) return hit;
            StaResult<byte[]?> extraction;
            try { extraction = RunOnStaDetailed(() => Extract(source, size), StaTimeout); }
            catch
            {
                _cache[key] = new IconCacheEntry(null, DateTime.UtcNow + NegativeCacheTtl);
                throw;
            }
            if (extraction.Status == StaStatus.Saturated) return null;
            byte[]? png = extraction.Status == StaStatus.Completed ? extraction.Value : null;
            if (png is null)
            {
                _cache[key] = new IconCacheEntry(null, DateTime.UtcNow + NegativeCacheTtl);
                return null;
            }
            if (_cache.Count > 256) _cache.Clear();
            return _cache.GetOrAdd(key, new IconCacheEntry(png, DateTime.MaxValue)).Png;
        }
        catch (Exception ex)
        {
            AppLog.Write("shell icon: " + ex.Message);
            return null;
        }
    }

    private static bool TryGetCached(string key, out byte[]? png)
    {
        if (_cache.TryGetValue(key, out var entry))
        {
            if (entry.ExpiresAt == DateTime.MaxValue || entry.ExpiresAt > DateTime.UtcNow)
            {
                png = entry.Png;
                return true;
            }
            _cache.TryRemove(key, out _);
        }
        png = null;
        return false;
    }

    /// <summary>
    /// The file or folder a shortcut points to, or null (no target, such as a Store app, or the shortcut has an icon
    /// of its own, which the shortcut itself shows).
    /// </summary>
    public static string? ShortcutTarget(string lnk) => OnStaThread<string?>(() =>
    {
        object? obj = null;
        try
        {
            obj = Activator.CreateInstance(Type.GetTypeFromCLSID(CLSID_ShellLink)!);
            ((IPersistFile)obj!).Load(lnk, 0 /* STGM_READ */);
            var link = (IShellLinkW)obj;
            var icon = new StringBuilder(1024);
            link.GetIconLocation(icon, icon.Capacity, out _);
            if (icon.Length > 0) return null;   // a custom icon: the shortcut's own picture is the right one
            var sb = new StringBuilder(1024);
            link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
            string t = Environment.ExpandEnvironmentVariables(sb.ToString());
            return t.Length > 0 ? t : null;
        }
        catch (Exception) { return null; }
        finally { if (obj is not null) Marshal.ReleaseComObject(obj); }
    }, null);

    // ---------- extraction ----------

    private static byte[]? Extract(string path, int size)
    {
        Guid iid = typeof(IShellItemImageFactory).GUID;
        int hr = SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var factory);
        if (hr != 0 || factory is null) return null;
        IntPtr hbmp = IntPtr.Zero;
        try
        {
            hr = factory.GetImage(new SIZE { cx = size, cy = size }, SIIGBF_ICONONLY | SIIGBF_BIGGERSIZEOK, out hbmp);
            if (hr != 0 || hbmp == IntPtr.Zero) return null;
            BitmapSource? src = ToBitmapSource(hbmp);
            if (src is null) return null;
            if (src.PixelWidth != size || src.PixelHeight != size)
            {
                double k = (double)size / Math.Max(src.PixelWidth, src.PixelHeight);
                src = new TransformedBitmap(src, new ScaleTransform(k, k));
                if (src.PixelWidth != size || src.PixelHeight != size) src = Center(src, size);
            }
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(src));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        }
        finally
        {
            if (hbmp != IntPtr.Zero) DeleteObject(hbmp);
            Marshal.ReleaseComObject(factory);
        }
    }

    // The 32-bit pixels of the bitmap with their alpha (CreateBitmapSourceFromHBitmap drops it for some bitmaps).
    private static BitmapSource? ToBitmapSource(IntPtr hbmp)
    {
        if (GetObject(hbmp, Marshal.SizeOf<BITMAP>(), out BITMAP bm) == 0 || bm.bmWidth <= 0 || bm.bmHeight == 0) return null;
        int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
        var bi = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(), biWidth = w, biHeight = -h,   // top-down rows
            biPlanes = 1, biBitCount = 32, biCompression = 0 /* BI_RGB */,
        };
        var pixels = new byte[w * h * 4];
        IntPtr dc = GetDC(IntPtr.Zero);
        try
        {
            if (GetDIBits(dc, hbmp, 0, (uint)h, pixels, ref bi, 0 /* DIB_RGB_COLORS */) == 0) return null;
        }
        finally { ReleaseDC(IntPtr.Zero, dc); }

        // no alpha at all (a 24-bit picture): opaque. Otherwise the shell usually gives premultiplied colours; if a
        // colour is brighter than its alpha it can't be premultiplied, so it's straight alpha.
        bool anyAlpha = false, premultiplied = true;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte a = pixels[i + 3];
            if (a != 0) anyAlpha = true;
            if (pixels[i] > a || pixels[i + 1] > a || pixels[i + 2] > a) premultiplied = false;
        }
        if (!anyAlpha) for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
        var format = anyAlpha && premultiplied ? PixelFormats.Pbgra32 : PixelFormats.Bgra32;
        var src = BitmapSource.Create(w, h, 96, 96, format, null, pixels, w * 4);
        src.Freeze();
        return src;
    }

    private static BitmapSource Center(BitmapSource src, int size)
    {
        var dv = new DrawingVisual();
        using (var g = dv.RenderOpen())
            g.DrawImage(src, new System.Windows.Rect((size - src.PixelWidth) / 2.0, (size - src.PixelHeight) / 2.0, src.PixelWidth, src.PixelHeight));
        var rt = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        rt.Render(dv);
        return rt;
    }

    // WPF imaging and the shell's COM objects want an STA thread; the web server calls from thread-pool threads.
    private static readonly TimeSpan StaTimeout = TimeSpan.FromSeconds(5);
    private static T OnStaThread<T>(Func<T> work, T onTimeout) => RunOnSta(work, onTimeout, StaTimeout);
    private const int MaxAuxiliaryStaThreads = 4;
    private static int _auxiliaryStaThreads;
    private enum StaStatus { Completed, TimedOut, Saturated }
    private readonly record struct StaResult<T>(StaStatus Status, T Value);

    /// <summary>
    /// Runs <paramref name="work"/> on a new STA thread. A shell extension that hangs must not hold a web request:
    /// after <paramref name="timeout"/> the answer is <paramref name="onTimeout"/> and the background thread is
    /// left to finish on its own.
    /// </summary>
    public static T RunOnSta<T>(Func<T> work, T onTimeout, TimeSpan timeout)
    {
        var result = RunOnStaDetailed(work, timeout);
        if (result.Status == StaStatus.TimedOut) AppLog.Write("shell icon: gave up waiting for the shell");
        return result.Status == StaStatus.Completed ? result.Value : onTimeout;
    }

    private static StaResult<T> RunOnStaDetailed<T>(Func<T> work, TimeSpan timeout)
    {
        if (Interlocked.Increment(ref _auxiliaryStaThreads) > MaxAuxiliaryStaThreads)
        {
            Interlocked.Decrement(ref _auxiliaryStaThreads);
            return new StaResult<T>(StaStatus.Saturated, default!);
        }
        T result = default!;
        Exception? error = null;
        var t = new Thread(() =>
        {
            try { result = work(); }
            catch (Exception ex) { error = ex; }
            finally { Interlocked.Decrement(ref _auxiliaryStaThreads); }
        }) { IsBackground = true, Name = "AirPlayWin shell icon" };
        try
        {
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }
        catch
        {
            Interlocked.Decrement(ref _auxiliaryStaThreads);
            throw;
        }
        if (!t.Join(timeout))
        {
            return new StaResult<T>(StaStatus.TimedOut, default!);
        }
        if (error is not null) throw error;
        return new StaResult<T>(StaStatus.Completed, result);
    }

    // ---------- interop ----------

    private const int SIIGBF_BIGGERSIZEOK = 0x1, SIIGBF_ICONONLY = 0x4;
    private static readonly Guid CLSID_ShellLink = new("00021401-0000-0000-C000-000000000046");

    [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public ushort bmPlanes, bmBitsPixel; public IntPtr bmBits; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight; public ushort biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm);
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport, Guid("0000010b-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string? pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid, out IShellItemImageFactory ppv);

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int AssocQueryString(int flags, int str, string pszAssoc, string? pszExtra, StringBuilder pszOut, ref uint pcchOut);

    [DllImport("gdi32.dll")] private static extern int GetObject(IntPtr h, int c, out BITMAP pv);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, [Out] byte[] bits, ref BITMAPINFOHEADER bi, uint usage);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
}
