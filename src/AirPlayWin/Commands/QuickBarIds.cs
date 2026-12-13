namespace AirPlayWin.Commands;

/// <summary>Ids pinned to the PC window's quick bar (AppSettings.PcQuickBar).</summary>
public static class QuickBarIds
{
    /// <summary>The bar of a new install, or of a settings.json that has none / only unknown ids.</summary>
    public static IReadOnlyList<string> Default { get; } = new[] { "sound", "mic", "clip", "screenshot", "record" };

    /// <summary>Most buttons the bar takes; pinning more asks to remove one first.</summary>
    public const int Max = 8;

    /// <summary>Ids of the PC command catalog.</summary>
    public static IReadOnlySet<string> Known { get; } = PcCommandCatalog.All.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>Keeps the known ids once each, in order, up to Max; nothing left (null, empty, only unknown) gives the defaults.</summary>
    public static List<string> Sanitize(IEnumerable<string>? ids, IReadOnlySet<string> known)
    {
        var result = new List<string>();
        if (ids is not null)
            foreach (var id in ids)
                if (result.Count < Max && id is not null && known.Contains(id) && !result.Contains(id))
                    result.Add(id);
        return result.Count > 0 ? result : Default.ToList();
    }
}
