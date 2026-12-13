namespace AirPlayWin.Controls;

/// <summary>A screen rectangle in physical pixels (Left/Top inclusive, Right/Bottom exclusive).</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public PixelRect Intersect(PixelRect o) =>
        new(Math.Max(Left, o.Left), Math.Max(Top, o.Top), Math.Min(Right, o.Right), Math.Min(Bottom, o.Bottom));
}

/// <summary>Where the floating bar goes over the video. Everything in physical pixels, so it works the same on every
/// monitor whatever its scale: the caller gives the video's rectangle on screen and the bar's size at that scale.</summary>
public static class MirrorToolbarPlacement
{
    /// <summary>Gap between the bar and the bottom edge of the video, in DIPs.</summary>
    public const double BottomMarginDips = 16;

    /// <summary>Top-left corner of the bar: centred on the part of the video that is on <paramref name="screen"/> (the
    /// monitor in full screen, else its work area: a maximized / full-screen window overhangs the monitor by its resize
    /// border), <see cref="BottomMarginDips"/> above its bottom edge, never above its top edge.</summary>
    public static (int X, int Y) Place(PixelRect video, PixelRect screen, int barWidth, int barHeight, double dpiScale)
    {
        var seen = video.Intersect(screen);
        return Place(seen.IsEmpty ? video : seen, barWidth, barHeight, dpiScale);
    }

    /// <summary>Top-left corner of the bar: centred on the video, <see cref="BottomMarginDips"/> above its bottom edge,
    /// never above its top edge.</summary>
    public static (int X, int Y) Place(PixelRect video, int barWidth, int barHeight, double dpiScale)
    {
        int x = video.Left + (video.Width - barWidth) / 2;
        int y = video.Bottom - barHeight - ToPixels(BottomMarginDips, dpiScale);
        return (x, Math.Max(video.Top, y));
    }

    /// <summary>DIPs to physical pixels, rounded up so the bar is never cut short.</summary>
    public static int ToPixels(double dips, double dpiScale) => (int)Math.Ceiling(dips * dpiScale - 1e-9);
}

/// <summary>Hides the bar after a while without use: the count restarts on every poke (pointer moved over the video,
/// a button pressed) and holds while the bar has the keyboard focus or the pointer is on it.</summary>
public sealed class ToolbarAutoHide(TimeSpan idle)
{
    private DateTime _last = DateTime.MinValue;

    public TimeSpan Idle => idle;

    public void Poke(DateTime now) => _last = now;

    public bool ShouldHide(DateTime now, bool focused, bool hovered)
    {
        if (focused || hovered)
        {
            _last = now;   // in use: the idle time counts from when it's left alone
            return false;
        }
        return now - _last >= idle;
    }
}
