using System;
using System.Linq;
using AirPlayWin;
using Xunit;

namespace AirPlayWin.Tests;

public class ActivityFeedTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 10, 45, 0);

    private static FeedEntry At(DateTime when, string title) => new(when, "", title, "");

    [Fact]
    public void Events_and_files_are_merged_newest_first()
    {
        var events = new[] { At(Now.AddMinutes(-1), "iPhone se conectó"), At(Now.AddMinutes(-30), "Captura guardada") };
        var files = new[] { At(Now.AddMinutes(-5), "IMG_6741.png"), At(Now.AddMinutes(-50), "presupuesto.pdf") };

        var rows = ActivityFeed.Build(events, files, Now);

        Assert.Equal(new[] { "iPhone se conectó", "IMG_6741.png", "Captura guardada", "presupuesto.pdf" },
                     rows.Cast<FeedEntry>().Select(r => r.Title));
    }

    [Fact]
    public void Today_has_no_heading_and_older_days_do()
    {
        var events = new[] { At(Now.AddMinutes(-2), "hoy"), At(Now.AddDays(-1), "ayer"), At(Now.AddDays(-3), "antes") };

        var rows = ActivityFeed.Build(events, Array.Empty<FeedEntry>(), Now);

        Assert.IsType<FeedEntry>(rows[0]);
        Assert.Equal("Ayer", Assert.IsType<FeedDay>(rows[1]).Label);
        Assert.Equal("ayer", Assert.IsType<FeedEntry>(rows[2]).Title);
        Assert.Equal("10 de diciembre", Assert.IsType<FeedDay>(rows[3]).Label);
        Assert.Equal("antes", Assert.IsType<FeedEntry>(rows[4]).Title);
    }

    [Fact]
    public void Only_the_newest_entries_are_kept()
    {
        var files = Enumerable.Range(0, 30).Select(i => At(Now.AddMinutes(-i), "f" + i));

        var rows = ActivityFeed.Build(Array.Empty<FeedEntry>(), files, Now, max: 10);

        Assert.Equal(10, rows.Count);
        Assert.Equal("f0", ((FeedEntry)rows[0]).Title);
        Assert.Equal("f9", ((FeedEntry)rows[9]).Title);
    }

    [Fact]
    public void Other_years_show_the_year()
        => Assert.Equal("31 de diciembre de 2025", ActivityFeed.DayLabel(new DateTime(2025, 12, 31), Now));
}
