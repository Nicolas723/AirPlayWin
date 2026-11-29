using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AirPlayWin.Services;

/// <summary>
/// Lock, sleep, screen off, restart and shut down, now or after a delay (sleep timer).
/// Delayed actions are kept by AirPlayWin (closing the app cancels them); shut down / restart then go
/// through shutdown.exe with a short grace period so Windows shows its own notice.
/// </summary>
public static class PcPower
{
    public static readonly string[] Actions = ["lock", "sleep", "screenoff", "restart", "shutdown"];

    private static readonly object _gate = new();
    private static Timer? _timer, _warnTimer;

    /// <summary>Raised one minute before a timed action runs: human-readable text.</summary>
    public static event Action<string>? Warning;

    /// <summary>Pending delayed action ("sleep", "restart", "shutdown") and when it runs.</summary>
    public static (string Action, DateTimeOffset Due)? Scheduled { get; private set; }

    /// <summary>Raised when an action is scheduled, cancelled or run: human-readable text.</summary>
    public static event Action<string>? Changed;

    public static void Run(string action, int minutes)
    {
        if (!Actions.Contains(action)) throw new ArgumentException("unknown action", nameof(action));
        if (minutes <= 0 || action is "lock" or "screenoff")
        {
            Execute(action);
            return;
        }
        minutes = Math.Min(minutes, 24 * 60);
        lock (_gate)
        {
            _timer?.Dispose();
            var due = DateTimeOffset.Now.AddMinutes(minutes);
            Scheduled = (action, due);
            _timer = new Timer(_ => Fire(), null, TimeSpan.FromMinutes(minutes), Timeout.InfiniteTimeSpan);
            _warnTimer?.Dispose();
            _warnTimer = minutes > 1
                ? new Timer(_ => Warning?.Invoke($"{Label(action)} del PC en 1 minuto"), null, TimeSpan.FromMinutes(minutes - 1), Timeout.InfiniteTimeSpan)
                : null;
        }
        AppLog.Write($"pc power: {action} scheduled in {minutes} min");
        Changed?.Invoke($"{Label(action)} programado a las {DateTimeOffset.Now.AddMinutes(minutes):HH:mm}");
    }

    public static bool Cancel()
    {
        bool had;
        lock (_gate)
        {
            had = Scheduled is not null;
            _timer?.Dispose();
            _timer = null;
            _warnTimer?.Dispose();
            _warnTimer = null;
            Scheduled = null;
        }
        // also abort a shutdown already handed to Windows (grace period)
        try { Process.Start(new ProcessStartInfo("shutdown.exe", "/a") { CreateNoWindow = true, UseShellExecute = false })?.Dispose(); }
        catch (Exception) { }
        if (had)
        {
            AppLog.Write("pc power: scheduled action cancelled");
            Changed?.Invoke("Temporizador de energía cancelado");
        }
        return had;
    }

    public static string Label(string action) => action switch
    {
        "lock" => "Bloqueo",
        "sleep" => "Suspensión",
        "screenoff" => "Apagado de pantalla",
        "restart" => "Reinicio",
        "shutdown" => "Apagado",
        _ => action,
    };

    private static void Fire()
    {
        string? action;
        lock (_gate)
        {
            action = Scheduled?.Action;
            Scheduled = null;
            _timer?.Dispose();
            _timer = null;
        }
        if (action is not null) Execute(action);
    }

    private static void Execute(string action)
    {
        AppLog.Write("pc power: " + action);
        Changed?.Invoke(Label(action) + " desde el iPhone");
        switch (action)
        {
            case "lock":
                LockWorkStation();
                break;
            case "screenoff":
                // after a short pause, so the tap that triggered it does not wake the screen again
                Task.Delay(600).ContinueWith(t => SendMessageTimeout(HWND_BROADCAST, WM_SYSCOMMAND, (IntPtr)SC_MONITORPOWER, (IntPtr)2, 0x2, 1000, out _));
                break;
            case "sleep":
                Task.Delay(800).ContinueWith(_ => SetSuspendState(false, false, false));   // let the HTTP reply go out
                break;
            case "restart":
                Shutdown("/r /t 5");
                break;
            case "shutdown":
                Shutdown("/s /t 5");
                break;
        }
    }

    private static void Shutdown(string args)
    {
        Process.Start(new ProcessStartInfo("shutdown.exe", args + " /c \"AirPlayWin (desde el iPhone)\"")
        { CreateNoWindow = true, UseShellExecute = false })?.Dispose();
    }

    private static readonly IntPtr HWND_BROADCAST = new(0xFFFF);
    private const uint WM_SYSCOMMAND = 0x0112;
    private const int SC_MONITORPOWER = 0xF170;

    [DllImport("user32.dll")] private static extern bool LockWorkStation();
    [DllImport("powrprof.dll")] private static extern bool SetSuspendState(bool hibernate, bool force, bool disableWakeEvents);
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
}
