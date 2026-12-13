using System.Globalization;
using System.Text;

namespace AirPlayWin.Commands;

/// <summary>Búsqueda de comandos; replica FileShare/web/js/search.js.</summary>
public static class CommandSearch
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        bool space = false;
        foreach (var ch in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
            {
                if (space && sb.Length > 0) sb.Append(' ');
                space = false;
                sb.Append(ch);
            }
            else space = true;
        }
        return sb.ToString();
    }

    public static IReadOnlyList<PcCommand> Find(IEnumerable<PcCommand> commands, string? query)
    {
        var words = Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return Array.Empty<PcCommand>();
        var scored = new List<(PcCommand Cmd, int Total, string Title)>();
        foreach (var c in commands)
        {
            var title = Normalize(c.Title);
            var kw = Normalize(string.Join(' ', c.Keywords));
            var sub = Normalize(c.Subtitle);
            int total = 0;
            bool all = true;
            foreach (var w in words)
            {
                int s = (title.Contains(w, StringComparison.Ordinal) ? 3 : 0)
                      + (kw.Contains(w, StringComparison.Ordinal) ? 2 : 0)
                      + (sub.Contains(w, StringComparison.Ordinal) ? 1 : 0);
                if (s == 0) { all = false; break; }
                total += s;
            }
            if (all) scored.Add((c, total, title));
        }
        return scored.OrderByDescending(x => x.Total)
                     .ThenBy(x => x.Title, StringComparer.Ordinal)
                     .Select(x => x.Cmd).ToList();
    }
}
