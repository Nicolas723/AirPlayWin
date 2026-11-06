namespace AirPlayWin;

/// <summary>Tiny thread-safe app log: %LOCALAPPDATA%\AirPlayWin\logs\app.log (recreated each start).</summary>
public static class AppLog
{
    private static readonly object Gate = new();
    private static StreamWriter? _writer;

    public static void Init()
    {
        try
        {
            Directory.CreateDirectory(AppSettings.LogFolder);
            _writer = new StreamWriter(Path.Combine(AppSettings.LogFolder, "app.log"), append: false) { AutoFlush = true };
            Write("AirPlayWin started");
        }
        catch
        {
            _writer = null;   // logging is best effort
        }
    }

    public static void Write(string message)
    {
        lock (Gate)
        {
            try { _writer?.WriteLine($"{DateTime.Now:HH:mm:ss.fff}  {message}"); } catch { }
        }
    }
}
