using System.Runtime.InteropServices;

namespace AirPlayWin.Services;

/// <summary>
/// Keeps the PC (and its screen) awake. SetThreadExecutionState is per thread and lasts until that
/// thread resets it or exits, so a dedicated thread holds it while the feature is on; request threads
/// (Kestrel, UI) can't. Set returns only once the state is applied or cleared.
/// </summary>
public static class KeepAwake
{
    private const uint EsContinuous = 0x80000000, EsSystemRequired = 0x1, EsDisplayRequired = 0x2;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    private static readonly object _gate = new();
    private static Thread? _thread;
    private static ManualResetEventSlim? _stop;

    public static bool IsOn { get { lock (_gate) return _thread != null; } }

    /// <summary>Switches it over, reading and changing the state under one lock (two taps at once can't both see "off").</summary>
    public static bool Toggle()
    {
        lock (_gate)
        {
            bool on = _thread == null;
            Set(on);
            return on;
        }
    }

    public static void Set(bool on)
    {
        lock (_gate)
        {
            if (on == (_thread != null)) return;
            if (on)
            {
                var stop = new ManualResetEventSlim(false);
                using var started = new ManualResetEventSlim(false);
                var t = new Thread(() =>
                {
                    try
                    {
                        try
                        {
                            if (SetThreadExecutionState(EsContinuous | EsSystemRequired | EsDisplayRequired) == 0)
                                AppLog.Write("Keep awake: Windows no pudo mantener el equipo activo");
                        }
                        catch (Exception ex) { AppLog.Write("Keep awake start: " + ex.Message); }
                        finally { started.Set(); }
                        stop.Wait();
                    }
                    catch (Exception ex) { AppLog.Write("Keep awake thread: " + ex.Message); }
                    finally
                    {
                        try
                        {
                            if (SetThreadExecutionState(EsContinuous) == 0)
                                AppLog.Write("Keep awake: Windows no pudo restaurar el estado de energía");
                        }
                        catch (Exception ex) { AppLog.Write("Keep awake reset: " + ex.Message); }
                    }
                })
                { IsBackground = true, Name = "KeepAwake" };
                t.Start();
                if (!started.Wait(TimeSpan.FromSeconds(5)))
                {
                    stop.Set();
                    t.Join();
                    stop.Dispose();
                    throw new TimeoutException("Keep awake thread did not start in time");
                }
                _thread = t; _stop = stop;
                AppLog.Write("Keep awake: on");
            }
            else
            {
                var stop = _stop!;
                stop.Set();
                _thread!.Join();
                _thread = null; _stop = null;
                stop.Dispose();
                AppLog.Write("Keep awake: off");
            }
        }
    }
}
