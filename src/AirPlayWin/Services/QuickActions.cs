using System.Diagnostics;
using System.Text.Json;

namespace AirPlayWin.Services;

/// <summary>A button of the phone's action pad.</summary>
/// <param name="Kind">"app" (path to an .exe/.lnk), "url" (http/https/ms-settings:), "folder", "keys" ("ctrl+shift+s"), "text", "command" (cmd /c).</param>
public sealed record QuickAction(string Id, string Name, string Icon, string Kind, string Target);

public sealed record StartApp(string Name, string Path);

/// <summary>
/// The configurable action pad (Stream Deck style). Actions are stored in %APPDATA%\AirPlayWin\actions.json,
/// edited from the phone and run on the PC. Only reachable when remote control is allowed.
/// </summary>
public static class QuickActions
{
    public static readonly string[] Kinds = ["app", "url", "folder", "keys", "text", "command"];
    private static readonly object _gate = new();
    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AirPlayWin", "actions.json");

    public static List<QuickAction> Load()
    {
        lock (_gate)
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var list = JsonSerializer.Deserialize<List<QuickAction>>(File.ReadAllText(FilePath));
                    if (list is null) return Defaults();
                    var (fixedList, changed) = Repair(list);
                    if (changed)
                    {
                        AppLog.Write("actions: repaired icons cut by an older version");
                        try { Write(fixedList); } catch (Exception ex) { AppLog.Write("actions: repair save failed: " + ex.Message); }
                    }
                    return fixedList;
                }
            }
            catch (Exception ex) { AppLog.Write("actions: load failed: " + ex.Message); }
            return Defaults();
        }
    }

    public static void Save(List<QuickAction> actions)
    {
        var clean = Clean(actions);
        lock (_gate) Write(clean);
    }

    /// <summary>Longest icon kept: an emoji (older pages) or a Phosphor icon name such as "presentation-chart".</summary>
    public const int MaxIconLength = 32;

    /// <summary>Drops invalid actions and trims the fields to their limits.</summary>
    public static List<QuickAction> Clean(IEnumerable<QuickAction> actions) => actions
        .Where(a => Kinds.Contains(a.Kind) && !string.IsNullOrWhiteSpace(a.Name) && a.Target is not null)
        .Take(60)
        .Select(a => a with
        {
            Id = string.IsNullOrWhiteSpace(a.Id) ? Guid.NewGuid().ToString("N")[..10] : a.Id,
            Name = a.Name.Trim()[..Math.Min(a.Name.Trim().Length, 40)],
            Icon = (a.Icon ?? "").Trim()[..Math.Min((a.Icon ?? "").Trim().Length, MaxIconLength)],
            Target = a.Target[..Math.Min(a.Target.Length, 2000)],
        }).ToList();

    // Icon names the page offers that are longer than the old 8-character limit, by what that limit left of them.
    // Keep in step with ACTION_ICONS in web/js/features/actions.js.
    private static readonly Dictionary<string, string> CutIcons = new[]
    {
        "rocket-launch", "chat-text", "lightning", "download-simple", "chart-bar", "calculator", "speaker-high", "microphone",
        "music-notes", "presentation-chart", "clipboard-text", "film-strip", "app-window", "game-controller",
    }.ToDictionary(n => n[..8], StringComparer.Ordinal);

    // Default actions whose emoji had no 8-character icon name: an older page turned the cut name into "star".
    private static readonly Dictionary<string, string> StarredDefaults = new()
    {
        ["downloads"] = "download-simple", ["taskmgr"] = "chart-bar", ["calc"] = "calculator",
    };

    /// <summary>
    /// Undoes the damage of the old 8-character icon limit: a cut icon name ("chart-ba") gets its full name back,
    /// and the default Descargas / Tareas / Calculadora actions left with "star" get their own icon.
    /// </summary>
    public static (List<QuickAction> Actions, bool Changed) Repair(List<QuickAction> actions)
    {
        bool changed = false;
        var result = actions.Select(a =>
        {
            string icon = a.Icon ?? "";
            string? fix = null;
            if (CutIcons.TryGetValue(icon, out var full)) fix = full;
            else if (icon == "star" && a.Id is not null && StarredDefaults.TryGetValue(a.Id, out var own)) fix = own;
            if (fix is null) return a;
            changed = true;
            return a with { Icon = fix };
        }).ToList();
        return (result, changed);
    }

    private static void Write(List<QuickAction> actions)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(actions, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Runs the action. Returns null on success or an error message.</summary>
    public static string? Run(QuickAction a)
    {
        try
        {
            switch (a.Kind)
            {
                case "app":
                    if (!File.Exists(a.Target) && !a.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return "No se encuentra la app.";
                    Shell(a.Target);
                    break;
                case "url":
                    if (!Uri.TryCreate(a.Target.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https" or "ms-settings"))
                        return "Solo enlaces http, https o ms-settings.";
                    Shell(uri.OriginalString);
                    break;
                case "folder":
                    string dir = Environment.ExpandEnvironmentVariables(a.Target.Trim().Trim('"'));
                    if (!Directory.Exists(dir)) return "La carpeta no existe.";
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true })?.Dispose();
                    break;
                case "keys":
                    if (!PcInput.PressCombo(a.Target)) return "Atajo de teclado no válido.";
                    break;
                case "text":
                    PcInput.TypeText(a.Target);
                    break;
                case "command":
                    Process.Start(new ProcessStartInfo("cmd.exe", "/c " + a.Target) { UseShellExecute = false, CreateNoWindow = true })?.Dispose();
                    break;
                default:
                    return "Tipo de acción desconocido.";
            }
            AppLog.Write($"action run: {a.Kind} '{a.Name}'");
            return null;
        }
        catch (Exception ex)
        {
            AppLog.Write($"action '{a.Name}' failed: {ex.Message}");
            return ex.Message;
        }
    }

    /// <summary>Apps from the Start menu (user + all users), for the "app" picker.</summary>
    public static List<StartApp> StartMenuApps()
    {
        var dirs = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
        };
        var byName = new Dictionary<string, StartApp>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var d in dirs.Where(Directory.Exists))
        {
            // enumeration is lazy: inaccessible subfolders must be skipped by the options, not a try around the call
            var opts = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
            try
            {
                foreach (var f in Directory.EnumerateFiles(d, "*.lnk", opts))
                {
                    string name = Path.GetFileNameWithoutExtension(f);
                    if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase) || name.Contains("desinstal", StringComparison.OrdinalIgnoreCase)) continue;
                    byName.TryAdd(name, new StartApp(name, f));
                }
            }
            catch (Exception ex) { AppLog.Write("actions: start menu scan failed in " + d + ": " + ex.Message); }
        }
        return byName.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static void Shell(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();

    private static List<QuickAction> Defaults() =>
    [
        new("explorer", "Explorador", "📁", "folder", "%USERPROFILE%"),
        new("downloads", "Descargas", "⬇️", "folder", "%USERPROFILE%\\Downloads"),
        new("taskmgr", "Tareas", "📊", "keys", "ctrl+shift+esc"),
        new("snip", "Recorte", "✂️", "keys", "win+shift+s"),
        new("desktop", "Escritorio", "🖥️", "keys", "win+d"),
        new("settings", "Configuración", "⚙️", "url", "ms-settings:"),
        new("calc", "Calculadora", "🧮", "app", "calc.exe"),
        new("youtube", "YouTube", "▶️", "url", "https://www.youtube.com"),
    ];
}
