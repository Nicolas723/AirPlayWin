using System.Globalization;

namespace AirPlayWin;

/// <summary>How an activity entry's icon is drawn: Live = green (connected, streaming), Alert = red (recording, PIN, update).</summary>
public enum FeedTone { Neutral, Live, Alert }

/// <summary>One row of the «Actividad» column: something that happened, or a file in the shared folder.</summary>
public sealed record FeedEntry(DateTime When, string Glyph, string Title, string Detail, FeedTone Tone = FeedTone.Neutral)
{
    public string Time => When.ToString("HH:mm", CultureInfo.InvariantCulture);
}

/// <summary>A day heading in the column («Ayer», «10 de diciembre»). Today has none.</summary>
public sealed record FeedDay(string Label);

/// <summary>Builds the single «Actividad» list: events and shared files merged, newest first, with day headings.</summary>
public static class ActivityFeed
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    public static IReadOnlyList<object> Build(IEnumerable<FeedEntry> events, IEnumerable<FeedEntry> files, DateTime now, int max = 100)
    {
        var rows = new List<object>();
        DateTime? day = null;
        // stable sort: on equal times an event stays before a file
        foreach (var e in events.Concat(files).OrderByDescending(e => e.When).Take(max))
        {
            var d = e.When.Date;
            if (day != d)
            {
                if (d != now.Date) rows.Add(new FeedDay(DayLabel(d, now)));
                day = d;
            }
            rows.Add(e);
        }
        return rows;
    }

    /// <summary>When a shared file goes in the list: a copied file keeps its old LastWriteTime, so a file added or
    /// received this session counts from that moment.</summary>
    public static DateTime FileTime(DateTime modified, DateTime? addedAt) =>
        addedAt is { } at && at > modified ? at : modified;

    public static string DayLabel(DateTime day, DateTime now)
    {
        if (day.Date == now.Date) return "Hoy";
        if (day.Date == now.Date.AddDays(-1)) return "Ayer";
        return day.ToString(day.Year == now.Year ? "d 'de' MMMM" : "d 'de' MMMM 'de' yyyy", Es);
    }
}
