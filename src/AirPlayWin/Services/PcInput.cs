using System.Runtime.InteropServices;
using System.Text.Json;

namespace AirPlayWin.Services;

/// <summary>
/// Mouse and keyboard input from the web app (touchpad, keyboard, presentation remote), injected with SendInput.
/// Messages are small JSON objects:
///   {"t":"move","dx":3,"dy":-2}   {"t":"click","b":"left|right|middle"}   {"t":"down"|"up","b":"left"}
///   {"t":"scroll","dy":-2,"dx":0} (wheel notches, fractions allowed)   {"t":"text","s":"hola"}
///   {"t":"key","k":"enter","m":["ctrl","shift"]}
/// Note: Windows blocks input into elevated windows (UIPI) unless AirPlayWin itself runs elevated.
/// </summary>
public sealed class PcInput
{
    private bool _leftDown, _rightDown, _middleDown;
    private double _scrollRestY, _scrollRestX;

    public void Handle(JsonElement msg)
    {
        string type = msg.TryGetProperty("t", out var t) ? t.GetString() ?? "" : "";
        switch (type)
        {
            case "move":
                Mouse(MOUSEEVENTF_MOVE, (int)Math.Round(Num(msg, "dx")), (int)Math.Round(Num(msg, "dy")));
                break;
            case "click":
                Button(Str(msg, "b"), down: true);
                Button(Str(msg, "b"), down: false);
                break;
            case "down":
                Button(Str(msg, "b"), down: true);
                break;
            case "up":
                Button(Str(msg, "b"), down: false);
                break;
            case "scroll":
                Scroll(Num(msg, "dy"), Num(msg, "dx"));
                break;
            case "text":
                Text(Str(msg, "s"));
                break;
            case "key":
                var mods = msg.TryGetProperty("m", out var m) && m.ValueKind == JsonValueKind.Array
                    ? m.EnumerateArray().Select(x => x.GetString() ?? "").ToArray() : [];
                Key(Str(msg, "k"), mods);
                break;
        }
    }

    /// <summary>Moves the pointer to a point of a monitor: (fx, fy) in 0..1 of <paramref name="monitor"/>.
    /// <paramref name="desktop"/> is the virtual desktop in physical pixels (see PcScreen.VirtualDesktop).</summary>
    public static void MoveAbsolute(PcMonitor monitor, (int X, int Y, int Width, int Height) desktop, double fx, double fy)
    {
        double px = monitor.X + Math.Clamp(fx, 0, 1) * (monitor.Width - 1);
        double py = monitor.Y + Math.Clamp(fy, 0, 1) * (monitor.Height - 1);
        int nx = (int)Math.Round((px - desktop.X) * 65535.0 / Math.Max(1, desktop.Width - 1));
        int ny = (int)Math.Round((py - desktop.Y) * 65535.0 / Math.Max(1, desktop.Height - 1));
        Mouse(MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK, nx, ny);
    }

    /// <summary>Releases any button left pressed (e.g. the phone disconnected in the middle of a drag).</summary>
    public void ReleaseAll()
    {
        if (_leftDown) Button("left", false);
        if (_rightDown) Button("right", false);
        if (_middleDown) Button("middle", false);
    }

    // ---------- mouse ----------

    private void Button(string b, bool down)
    {
        switch (b)
        {
            case "right": if (_rightDown == down) return; _rightDown = down; Mouse(down ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP); break;
            case "middle": if (_middleDown == down) return; _middleDown = down; Mouse(down ? MOUSEEVENTF_MIDDLEDOWN : MOUSEEVENTF_MIDDLEUP); break;
            default: if (_leftDown == down) return; _leftDown = down; Mouse(down ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP); break;
        }
    }

    private void Scroll(double dy, double dx)
    {
        // fractional notches accumulate so slow two-finger scrolling still moves smoothly
        _scrollRestY += dy * WHEEL_DELTA;
        _scrollRestX += dx * WHEEL_DELTA;
        int y = (int)_scrollRestY, x = (int)_scrollRestX;
        _scrollRestY -= y; _scrollRestX -= x;
        if (y != 0) Mouse(MOUSEEVENTF_WHEEL, 0, 0, (uint)(-y));   // finger up = content up = wheel down
        if (x != 0) Mouse(MOUSEEVENTF_HWHEEL, 0, 0, (uint)x);
    }

    private static void Mouse(uint flags, int dx = 0, int dy = 0, uint data = 0)
    {
        var input = new INPUT { type = INPUT_MOUSE };
        input.u.mi = new MOUSEINPUT { dx = dx, dy = dy, mouseData = data, dwFlags = flags };
        Send([input]);
    }

    // ---------- keyboard ----------

    /// <summary>A lone Alt tap (lets SetForegroundWindow work from a background process).</summary>
    public static void TapAlt() => Send([KeyInput(0x12, false), KeyInput(0x12, true)]);

    /// <summary>Types text as Unicode keystrokes (action pad "text").</summary>
    public static void TypeText(string s) => Text(s);

    /// <summary>Presses a combination like "ctrl+shift+s" or "win+d". False if a key name is unknown.</summary>
    public static bool PressCombo(string combo)
    {
        var parts = combo.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || parts.Any(p => VirtualKey(p) is null)) return false;
        Key(parts[^1], parts[..^1]);
        return true;
    }

    private static void Text(string s)
    {
        if (s.Length == 0 || s.Length > 2000) return;
        var inputs = new List<INPUT>(s.Length * 2);
        foreach (char c in s)
        {
            if (c == '\n') { inputs.AddRange(KeyPair(VK_RETURN)); continue; }
            if (c == '\r') continue;
            // KEYEVENTF_UNICODE types any character (accents, ñ, emoji as surrogate pairs) whatever the keyboard layout
            foreach (uint up in new uint[] { 0, KEYEVENTF_KEYUP })
            {
                var i = new INPUT { type = INPUT_KEYBOARD };
                i.u.ki = new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE | up };
                inputs.Add(i);
            }
        }
        Send([.. inputs]);
    }

    private static void Key(string name, string[] mods)
    {
        ushort? vk = VirtualKey(name);
        if (vk is null) return;
        var modVks = mods.Select(VirtualKey).Where(v => v is not null).Select(v => v!.Value).Distinct().ToArray();
        var inputs = new List<INPUT>();
        foreach (var mvk in modVks) inputs.Add(KeyInput(mvk, false));
        inputs.AddRange(KeyPair(vk.Value));
        foreach (var mvk in modVks.Reverse()) inputs.Add(KeyInput(mvk, true));
        Send([.. inputs]);
    }

    private static IEnumerable<INPUT> KeyPair(ushort vk) => [KeyInput(vk, false), KeyInput(vk, true)];

    private static INPUT KeyInput(ushort vk, bool up)
    {
        var i = new INPUT { type = INPUT_KEYBOARD };
        uint flags = up ? KEYEVENTF_KEYUP : 0;
        if (IsExtended(vk)) flags |= KEYEVENTF_EXTENDEDKEY;
        i.u.ki = new KEYBDINPUT { wVk = vk, dwFlags = flags };
        return i;
    }

    private static bool IsExtended(ushort vk) => vk is >= 0x21 and <= 0x2E   // PgUp..Delete, arrows, Home/End, Insert
                                               or 0x5B or 0x5C or 0x5D;        // Win keys, menu

    private static ushort? VirtualKey(string name)
    {
        name = name.ToLowerInvariant();
        if (name.Length == 1 && name[0] is >= 'a' and <= 'z') return (ushort)char.ToUpperInvariant(name[0]);
        if (name.Length == 1 && name[0] is >= '0' and <= '9') return name[0];
        if (name.Length is 2 or 3 && name[0] == 'f' && int.TryParse(name[1..], out int f) && f is >= 1 and <= 12) return (ushort)(0x70 + f - 1);
        return name switch
        {
            "enter" => VK_RETURN, "backspace" => 0x08, "tab" => 0x09, "esc" => 0x1B, "space" => 0x20,
            "pageup" => 0x21, "pagedown" => 0x22, "end" => 0x23, "home" => 0x24,
            "left" => 0x25, "up" => 0x26, "right" => 0x27, "down" => 0x28, "insert" => 0x2D, "delete" => 0x2E,
            "win" => 0x5B, "menu" => 0x5D,
            "shift" => 0x10, "ctrl" => 0x11, "alt" => 0x12,
            "volup" => 0xAF, "voldown" => 0xAE, "mute" => 0xAD,
            "playpause" => 0xB3, "next" => 0xB0, "prev" => 0xB1,
            _ => null,
        };
    }

    // ---------- helpers ----------

    private static double Num(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Clamp(v.GetDouble(), -5000, 5000) : 0;

    private static string Str(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static void Send(INPUT[] inputs)
    {
        if (inputs.Length == 0) return;
        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()) != inputs.Length)
            AppLog.Write($"pc input: SendInput blocked (error {Marshal.GetLastWin32Error()}; elevated window in front?)");
    }

    // ---------- interop ----------

    private const uint INPUT_MOUSE = 0, INPUT_KEYBOARD = 1;
    private const uint MOUSEEVENTF_MOVE = 0x1, MOUSEEVENTF_LEFTDOWN = 0x2, MOUSEEVENTF_LEFTUP = 0x4,
        MOUSEEVENTF_RIGHTDOWN = 0x8, MOUSEEVENTF_RIGHTUP = 0x10, MOUSEEVENTF_MIDDLEDOWN = 0x20, MOUSEEVENTF_MIDDLEUP = 0x40,
        MOUSEEVENTF_WHEEL = 0x800, MOUSEEVENTF_HWHEEL = 0x1000, MOUSEEVENTF_VIRTUALDESK = 0x4000, MOUSEEVENTF_ABSOLUTE = 0x8000;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x1, KEYEVENTF_KEYUP = 0x2, KEYEVENTF_UNICODE = 0x4;
    private const ushort VK_RETURN = 0x0D;
    private const int WHEEL_DELTA = 120;

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public InputUnion u; }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, INPUT[] inputs, int size);
}
