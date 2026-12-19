using System.Globalization;
using System.Text.RegularExpressions;

namespace WinUI3Template.Infrastructure.Helpers;

public static class NaturalSortHelper
{
    private static readonly Regex IsoDateRegex = new(@"^\d{4}-\d{2}-\d{2}(?:\s+\d{2}:\d{2}(?::\d{2})?)?", RegexOptions.Compiled);
    private static readonly Regex TrailingParenRegex = new(@"\s*\([^)]*\)\s*$", RegexOptions.Compiled);
    private static readonly Regex IndonesianNumberRegex = new(@"^[+-]?\d+(?:\.\d{3})*(?:,\d+)?$", RegexOptions.Compiled);
    private static readonly Regex PlainNumberRegex = new(@"^[+-]?\d+(?:\.\d+)?$", RegexOptions.Compiled);

    private static readonly string[] StripPrefixes =
    [
        "Rp ", "Saldo: Rp ", "Total: Rp ", "Awal: Rp ", "Tunai: Rp ",
        "Saldo: ", "Total: ", "Awal: ", "Tunai: ", "Kuota: ", "Ref: ",
        "M: ", "#"
    ];

    private static readonly string[] StripSuffixes =
    [
        "%", " pcs", " unit", " trx", " hari", " PO", " Struk"
    ];

    public static List<T> Sort<T>(IEnumerable<T> source, Func<T, string?> selector, bool descending)
    {
        var comparer = NaturalValueComparer.Instance;
        return descending
            ? source.OrderByDescending(selector, comparer).ToList()
            : source.OrderBy(selector, comparer).ToList();
    }

    public static int CompareStrings(string? x, string? y) => NaturalValueComparer.Instance.Compare(x, y);

    private sealed class NaturalValueComparer : IComparer<string?>
    {
        public static readonly NaturalValueComparer Instance = new();

        public int Compare(string? x, string? y)
        {
            bool xEmpty = IsEmpty(x);
            bool yEmpty = IsEmpty(y);
            if (xEmpty && yEmpty) return 0;
            if (xEmpty) return -1;
            if (yEmpty) return 1;

            var sx = x!.Trim();
            var sy = y!.Trim();

            // 1. ISO date / datetime comparison
            if (TryParseIsoDate(sx, out var dx) && TryParseIsoDate(sy, out var dy))
                return dx.CompareTo(dy);

            // 2. Formatted currency / numeric / percentage comparison
            if (TryParseNumber(sx, out var nx) && TryParseNumber(sy, out var ny))
                return nx.CompareTo(ny);

            // 3. Fallback case-insensitive string comparison
            return StringComparer.OrdinalIgnoreCase.Compare(sx, sy);
        }

        private static bool IsEmpty(string? s) =>
            string.IsNullOrWhiteSpace(s) || s.Trim() is "-" or "Belum pernah" or "∞";

        private static bool TryParseIsoDate(string s, out DateTime dt)
        {
            var m = IsoDateRegex.Match(s);
            if (m.Success && DateTime.TryParse(m.Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                return true;
            dt = default;
            return false;
        }

        private static bool TryParseNumber(string raw, out decimal result)
        {
            var s = raw.Trim();

            // Remove trailing parenthetical share like " (12,3%)"
            s = TrailingParenRegex.Replace(s, string.Empty).Trim();

            // Keep left side of " / " or " · " or " |" for compound cells like "5 / 10" or "M: 4 | K: 2"
            int slashIdx = s.IndexOf(" / ", StringComparison.Ordinal);
            if (slashIdx > 0) s = s[..slashIdx].Trim();
            int dotSepIdx = s.IndexOf(" · ", StringComparison.Ordinal);
            if (dotSepIdx > 0) s = s[..dotSepIdx].Trim();
            int pipeIdx = s.IndexOf(" | ", StringComparison.Ordinal);
            if (pipeIdx > 0) s = s[..pipeIdx].Trim();

            foreach (var p in StripPrefixes)
            {
                if (s.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                {
                    s = s[p.Length..].Trim();
                    break;
                }
            }

            // Handle "Rp " appearing again after a label prefix like "Saldo: Rp 10.000"
            if (s.StartsWith("Rp ", StringComparison.OrdinalIgnoreCase))
                s = s[3..].Trim();

            foreach (var suf in StripSuffixes)
            {
                if (s.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
                {
                    s = s[..^suf.Length].Trim();
                    break;
                }
            }

            // Strip trailing unit tokens (e.g., "247 PCS", "18 BOX")
            var parts = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && (IndonesianNumberRegex.IsMatch(parts[0]) || PlainNumberRegex.IsMatch(parts[0])))
                s = parts[0];

            // Handle Indonesian thousands/decimals: "1.250.000,50" -> "1250000.50"
            if (IndonesianNumberRegex.IsMatch(s))
            {
                var normalized = s.Replace(".", "").Replace(',', '.');
                if (decimal.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result))
                    return true;
            }

            if (PlainNumberRegex.IsMatch(s) &&
                decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result))
                return true;

            result = 0m;
            return false;
        }
    }
}

