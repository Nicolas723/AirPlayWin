namespace AirPlayWin.Native;

/// <summary>
/// Makes airplay_core.dll's dependencies (GStreamer, GLib, OpenSSL, libplist...) findable.
/// Search order:
///   1. &lt;app&gt;\runtime\bin   (bundled runtime, used by the installer build)
///   2. C:\msys64\ucrt64\bin (development machine with MSYS2)
/// </summary>
internal static class NativeRuntime
{
    public static string? RuntimeBin { get; private set; }

    public static bool Setup(out string error)
    {
        error = "";
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "runtime", "bin"),
            Environment.GetEnvironmentVariable("AIRPLAYWIN_RUNTIME") ?? "",
            @"C:\msys64\ucrt64\bin",
        ];
        RuntimeBin = candidates.FirstOrDefault(d => d.Length > 0 && File.Exists(Path.Combine(d, "libgstreamer-1.0-0.dll")));
        if (RuntimeBin is null)
        {
            error = "No se encontró el runtime de GStreamer.\n\nBuscado en:\n" + string.Join("\n", candidates.Where(c => c.Length > 0));
            return false;
        }

        // Dependent DLLs of airplay_core.dll are resolved through PATH.
        string path = Environment.GetEnvironmentVariable("PATH") ?? "";
        Environment.SetEnvironmentVariable("PATH", RuntimeBin + ";" + path);

        // Bundled runtime: point GStreamer at its plugins and keep its registry cache per-user.
        string pluginDir = Path.GetFullPath(Path.Combine(RuntimeBin, "..", "lib", "gstreamer-1.0"));
        if (RuntimeBin.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase) && Directory.Exists(pluginDir))
        {
            string runtimeRoot = Path.GetFullPath(Path.Combine(RuntimeBin, ".."));
            // only the bundled plugins (never a system / MSYS2 GStreamer), with their own scanner
            Environment.SetEnvironmentVariable("GST_PLUGIN_SYSTEM_PATH_1_0", pluginDir);
            Environment.SetEnvironmentVariable("GST_PLUGIN_PATH_1_0", null);
            Environment.SetEnvironmentVariable("GST_PLUGIN_SCANNER_1_0",
                Path.Combine(runtimeRoot, "libexec", "gstreamer-1.0", "gst-plugin-scanner.exe"));
            Environment.SetEnvironmentVariable("GST_REGISTRY_1_0",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AirPlayWin", "gst-registry.bin"));
            // TLS (OpenSSL GIO module) for https streams in AirPlay video mode
            Environment.SetEnvironmentVariable("GIO_MODULE_DIR", Path.Combine(runtimeRoot, "lib", "gio", "modules"));
        }

        try
        {
            AirPlayReceiver.EnsureNativeLoaded();
        }
        catch (Exception ex)
        {
            error = "No se pudo cargar airplay_core.dll:\n\n" + ex.Message;
            return false;
        }
        return true;
    }
}
