using System;
using AirPlayWin.Controls;
using Xunit;

namespace AirPlayWin.Tests;

public class MirrorToolbarLogicTests
{
    // ---------- placement (physical pixels) ----------

    [Fact]
    public void Bar_is_centred_at_the_bottom_of_the_video_with_a_16_dip_margin()
    {
        var p = MirrorToolbarPlacement.Place(new PixelRect(100, 200, 900, 800), barWidth: 300, barHeight: 60, dpiScale: 1.0);
        Assert.Equal(100 + (800 - 300) / 2, p.X);
        Assert.Equal(800 - 60 - 16, p.Y);
    }

    [Fact]
    public void Margin_scales_with_the_monitor_dpi()
    {
        var p = MirrorToolbarPlacement.Place(new PixelRect(0, 0, 1500, 1200), barWidth: 450, barHeight: 90, dpiScale: 1.5);
        Assert.Equal(525, p.X);
        Assert.Equal(1200 - 90 - 24, p.Y);
    }

    [Fact]
    public void Video_on_a_monitor_left_of_the_primary_has_negative_coordinates()
    {
        var p = MirrorToolbarPlacement.Place(new PixelRect(-1920, 100, -1120, 700), barWidth: 200, barHeight: 50, dpiScale: 1.0);
        Assert.Equal(-1920 + 300, p.X);
        Assert.Equal(700 - 50 - 16, p.Y);
    }

    [Fact]
    public void Bar_wider_than_the_video_stays_centred_on_it()
    {
        var p = MirrorToolbarPlacement.Place(new PixelRect(100, 0, 300, 600), barWidth: 400, barHeight: 50, dpiScale: 1.0);
        Assert.Equal(0, p.X);   // overhangs both sides equally rather than drifting off to one side
    }

    [Fact]
    public void Very_short_video_keeps_the_bar_inside_its_top_edge()
    {
        var p = MirrorToolbarPlacement.Place(new PixelRect(0, 500, 800, 560), barWidth: 300, barHeight: 60, dpiScale: 1.0);
        Assert.Equal(500, p.Y);
    }

    [Fact]
    public void Full_screen_overhang_is_left_out_the_bar_sits_on_what_the_monitor_shows()
    {
        // a full-screen WPF window overhangs a 1920x1080 monitor by 7 px on every side
        var p = MirrorToolbarPlacement.Place(new PixelRect(-7, -7, 1927, 1087), new PixelRect(0, 0, 1920, 1080),
                                             barWidth: 227, barHeight: 62, dpiScale: 1.0);
        Assert.Equal((1920 - 227) / 2, p.X);
        Assert.Equal(1080 - 62 - 16, p.Y);
    }

    [Fact]
    public void Video_partly_below_the_work_area_keeps_the_bar_in_view()
    {
        var p = MirrorToolbarPlacement.Place(new PixelRect(100, 600, 500, 1200), new PixelRect(0, 0, 1920, 1040),
                                             barWidth: 200, barHeight: 50, dpiScale: 1.0);
        Assert.Equal(1040 - 50 - 16, p.Y);
    }

    [Fact]
    public void Video_entirely_off_the_screen_falls_back_to_the_video_itself()
    {
        var p = MirrorToolbarPlacement.Place(new PixelRect(-32000, -32000, -31600, -31200), new PixelRect(0, 0, 1920, 1080),
                                             barWidth: 200, barHeight: 50, dpiScale: 1.0);
        Assert.Equal(-32000 + 100, p.X);
    }

    [Theory]
    [InlineData(40.0, 1.0, 40)]
    [InlineData(40.0, 1.25, 50)]
    [InlineData(41.0, 1.5, 62)]   // 61.5 rounds up: the bar is never cut by a pixel
    public void Dips_to_pixels_rounds_up(double dips, double scale, int px)
        => Assert.Equal(px, MirrorToolbarPlacement.ToPixels(dips, scale));

    // ---------- auto-hide after 3 s idle ----------

    private static readonly DateTime T0 = new(2026, 12, 13, 10, 0, 0);

    [Fact]
    public void Hides_after_three_idle_seconds()
    {
        var idle = new ToolbarAutoHide(TimeSpan.FromSeconds(3));
        idle.Poke(T0);
        Assert.False(idle.ShouldHide(T0.AddSeconds(2.9), focused: false, hovered: false));
        Assert.True(idle.ShouldHide(T0.AddSeconds(3), focused: false, hovered: false));
    }

    [Fact]
    public void A_new_poke_restarts_the_count()
    {
        var idle = new ToolbarAutoHide(TimeSpan.FromSeconds(3));
        idle.Poke(T0);
        idle.Poke(T0.AddSeconds(2));
        Assert.False(idle.ShouldHide(T0.AddSeconds(4), focused: false, hovered: false));
        Assert.True(idle.ShouldHide(T0.AddSeconds(5), focused: false, hovered: false));
    }

    [Fact]
    public void Never_hides_while_it_has_the_keyboard_or_the_pointer()
    {
        var idle = new ToolbarAutoHide(TimeSpan.FromSeconds(3));
        idle.Poke(T0);
        Assert.False(idle.ShouldHide(T0.AddSeconds(10), focused: true, hovered: false));
        Assert.False(idle.ShouldHide(T0.AddSeconds(20), focused: false, hovered: true));
    }

    [Fact]
    public void The_count_starts_when_the_keyboard_or_pointer_leaves()
    {
        var idle = new ToolbarAutoHide(TimeSpan.FromSeconds(3));
        idle.Poke(T0);
        Assert.False(idle.ShouldHide(T0.AddSeconds(30), focused: false, hovered: true));   // pointer rests on it
        Assert.False(idle.ShouldHide(T0.AddSeconds(32), focused: false, hovered: false));  // left 2 s ago
        Assert.True(idle.ShouldHide(T0.AddSeconds(33), focused: false, hovered: false));
    }
}
