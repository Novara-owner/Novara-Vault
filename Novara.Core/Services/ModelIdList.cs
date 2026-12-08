using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Novara.Services;


public sealed record ModelIdParseResult(
    IReadOnlyList<string> Items,
    bool AmbiguousWhitespace,
    bool HadExplicitSeparator);

public static class ModelIdList
{
    private static readonly char[] ExplicitSeparators = { '\n', '\r', ',', '，', ';', '；' };


    private static readonly Regex DateWithSeparators = new(@"[-_. ](\d{4})[-_. ](\d{1,2})[-_. ](\d{1,2})$", RegexOptions.Compiled);
    private static readonly Regex Numeric8 = new(@"[-_. ](\d{8})$", RegexOptions.Compiled);
    private static readonly Regex Numeric6 = new(@"[-_. ](\d{6})$", RegexOptions.Compiled);
    private static readonly Regex Numeric4 = new(@"[-_. ](\d{4})$", RegexOptions.Compiled);
    private static readonly Regex Numeric3 = new(@"[-_. ](0\d{2})$", RegexOptions.Compiled);
    private const int MaxSuffixStripPasses = 3;


    public static ModelIdParseResult Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return new ModelIdParseResult(Array.Empty<string>(), false, false);

        var hadSeparator = raw.IndexOfAny(ExplicitSeparators) >= 0;
        var items = raw
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split(new[] { '\n', ',', '，', ';', '；' }, StringSplitOptions.None)
            .Select(part => part.Trim())
            .Where(part => part.Length > 0)
            .ToList();



        var trimmed = raw.Trim();
        var ambiguous = !hadSeparator && items.Count == 1 && trimmed.Any(char.IsWhiteSpace);
        return new ModelIdParseResult(items, ambiguous, hadSeparator);
    }


    public static string Canonical(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var text = raw.Trim();
        try { text = text.Normalize(NormalizationForm.FormKC); } catch { }
        text = text.ToLowerInvariant();

        var slash = text.LastIndexOf('/');
        if (slash >= 0 && slash + 1 < text.Length) text = text[(slash + 1)..];

        text = StripSnapshotSuffix(text);

        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
        return sb.ToString();
    }


    public static IReadOnlyList<string> Distinct(IEnumerable<string>? ids)
    {
        var result = new List<string>();
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var raw in ids ?? Enumerable.Empty<string>())
        {
            var item = (raw ?? "").Trim();
            if (item.Length == 0) continue;
            var key = Canonical(item);
            if (key.Length == 0) continue;

            if (!positions.TryGetValue(key, out var pos))
            {
                positions[key] = result.Count;
                result.Add(item);
            }
            else if (PrefersQualified(item, result[pos]))
            {
                result[pos] = item;
            }
        }
        return result;
    }


    public static IReadOnlyList<string> Merge(IEnumerable<string>? existing, IEnumerable<string>? incoming)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var raw in existing ?? Enumerable.Empty<string>())
        {
            var item = (raw ?? "").Trim();
            if (item.Length == 0) continue;
            var key = Canonical(item);
            if (key.Length == 0) continue;
            if (seen.Add(key)) result.Add(item);
        }

        foreach (var item in Distinct(incoming))
        {
            var key = Canonical(item);
            if (key.Length == 0) continue;
            if (seen.Add(key)) result.Add(item);
        }
        return result;
    }


    public static string Format(IEnumerable<string>? ids)
        => string.Join("\n", Distinct(ids));


    public static bool IsSameModel(string? a, string? b)
    {
        var ka = Canonical(a);
        return ka.Length > 0 && string.Equals(ka, Canonical(b), StringComparison.Ordinal);
    }

    private static bool PrefersQualified(string candidate, string current)
        => (candidate.Contains('/') || candidate.Contains('／'))
           && !(current.Contains('/') || current.Contains('／'));

    private static string StripSnapshotSuffix(string text)
    {
        for (var pass = 0; pass < MaxSuffixStripPasses; pass++)
        {
            var next = TryStripOneSuffix(text);
            if (next == null) break;
            text = next;
        }
        return text;
    }

    private static string? TryStripOneSuffix(string text)
    {
        var m = DateWithSeparators.Match(text);
        if (m.Success
            && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            && int.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var month)
            && int.TryParse(m.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var day)
            && IsValidYmd(year, month, day))
        {
            return Clip(text, m.Index);
        }

        m = Numeric8.Match(text);
        if (m.Success && m.Groups[1].Value.Length == 8
            && IsValidYmd(
                ParseInt(m.Groups[1].Value[..4]),
                ParseInt(m.Groups[1].Value.Substring(4, 2)),
                ParseInt(m.Groups[1].Value.Substring(6, 2))))
        {
            return Clip(text, m.Index);
        }

        m = Numeric6.Match(text);
        if (m.Success && m.Groups[1].Value.Length == 6
            && IsValidYmd(
                2000 + ParseInt(m.Groups[1].Value[..2]),
                ParseInt(m.Groups[1].Value.Substring(2, 2)),
                ParseInt(m.Groups[1].Value.Substring(4, 2))))
        {
            return Clip(text, m.Index);
        }

        m = Numeric4.Match(text);
        if (m.Success && m.Groups[1].Value.Length == 4
            && IsValidMonthDay(
                ParseInt(m.Groups[1].Value[..2]),
                ParseInt(m.Groups[1].Value.Substring(2, 2))))
        {
            return Clip(text, m.Index);
        }

        m = Numeric3.Match(text);
        if (m.Success)
            return Clip(text, m.Index);

        return null;
    }

    private static string? Clip(string text, int index)
        => index > 0 && text[..index].Trim().Length > 0 ? text[..index] : null;

    private static int ParseInt(string value)
        => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;

    private static bool IsValidYmd(int year, int month, int day)
        => year is >= 1900 and <= 2099
           && month is >= 1 and <= 12
           && day >= 1
           && day <= DateTime.DaysInMonth(year, month);

    private static bool IsValidMonthDay(int month, int day)
        => month is >= 1 and <= 12
           && day >= 1
           && day <= DateTime.DaysInMonth(2024, month);
}
