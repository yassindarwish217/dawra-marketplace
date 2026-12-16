using System.Net;
using System.Text.RegularExpressions;

namespace Marketplace;

// English is written in the code. When the visitor picks Arabic, every finished page is translated
// on the way out: text between tags and the readable attributes are looked up in Localization/ar.tsv.
// Shop, product and people names come from the database and are shown as they were written.
public static partial class Localizer
{
    public const string Cookie = "dawra.lang";
    private static readonly Dictionary<string, string> Arabic = new(StringComparer.Ordinal);
    private static readonly List<(string English, string Arabic)> Prefixes = [];

    static Localizer()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "Localization", "ar.tsv");
        foreach (var line in File.Exists(file) ? File.ReadLines(file) : [])
        {
            if (line.Length == 0 || line[0] == '#' || line.Split('\t') is not [var english, var arabic]) continue;
            if (english.EndsWith(' ')) Prefixes.Add((english, arabic));
            else Arabic[english] = arabic;
        }
        Prefixes.Sort((a, b) => b.English.Length.CompareTo(a.English.Length));
    }

    private static string Or(string text) => Lookup(text) ?? text;

    private static readonly string[] Months = ["يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"];
    // "16 Dec 2028" becomes "16 ديسمبر 2028" (Egyptian apps keep Western digits).
    private static string MonthOf(string abbreviation) =>
        DateTime.TryParseExact(abbreviation, "MMM", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
            ? Months[d.Month - 1] : abbreviation;
    private static string Date(string text) =>
        DateTime.TryParseExact(text, "d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
            ? $"{d.Day} {Months[d.Month - 1]} {d.Year}" : text;
    private static readonly (Regex Pattern, Func<Match, string> Replace)[] Rules =
    [
        (new(@"^Est\. (\d+) min$"), m => $"حوالي {m.Groups[1].Value} دقيقة"),
        (new(@"^(\d+) min$"), m => $"{m.Groups[1].Value} دقيقة"),
        (new(@"^Save up to (EGP [\d.,]+)$"), m => $"وفّر حتى {Or(m.Groups[1].Value)}"),
        (new(@"^(\d+) × (EGP [\d.,]+)$"), m => $"{m.Groups[1].Value} × {Or(m.Groups[2].Value)}"),
        (new(@"^(\d+)% off$"), m => $"خصم {m.Groups[1].Value}%"),
        (new(@"^(EGP [\d.,]+) off$"), m => $"خصم {Or(m.Groups[1].Value)}"),
        (new(@"^([A-Z][a-z]{2}) (\d{1,2}), (\d\d:\d\d)$"), m => $"{m.Groups[2].Value} {MonthOf(m.Groups[1].Value)}، {m.Groups[3].Value}"),
        (new(@"^Use by (.+)$"), m => $"صالحة حتى {Date(m.Groups[1].Value)}"),
        (new(@"^(\d{1,2} [A-Z][a-z]{2} \d{4})(, \d\d:\d\d)?$"), m => Date(m.Groups[1].Value) + m.Groups[2].Value.Replace(",", "،")),
        (new(@"^(\d+) reviews?$"), m => $"{m.Groups[1].Value} تقييم"),
        (new(@"^(\d+) open$"), m => $"{m.Groups[1].Value} مفتوح"),
        (new(@"^(\d+) waiting$"), m => $"{m.Groups[1].Value} في الانتظار"),
        (new(@"^(\d+) riders?$"), m => $"{m.Groups[1].Value} مندوب"),
        (new(@"^(.+): (\d+) open, (\d+) waiting, (\d+) riders, (.+)$"),
            m => $"{Or(m.Groups[1].Value)}: {m.Groups[2].Value} مفتوح، {m.Groups[3].Value} في الانتظار، {m.Groups[4].Value} مندوب، {Or(m.Groups[5].Value)}"),
        (new(@"^(\d+) stores?$"), m => $"{m.Groups[1].Value} متجر"),
        (new(@"^(\d+) orders?$"), m => $"{m.Groups[1].Value} طلب"),
        (new(@"^(\d+) products?$"), m => $"{m.Groups[1].Value} منتج"),
        (new(@"^One less (.+)$"), m => $"قلّل {m.Groups[1].Value}"),
        (new(@"^One more (.+)$"), m => $"زوّد {m.Groups[1].Value}"),
        (new(@"^Remove (.+) from this business\?$"), m => $"حذف {m.Groups[1].Value} من المتجر؟"),
        (new(@"^Remove phone (.+)$"), m => $"حذف الرقم {m.Groups[1].Value}"),
        (new(@"^Remove (.+)$"), m => $"حذف {m.Groups[1].Value}"),
        (new(@"^Progress: (.+)$"), m => $"مرحلة الطلب: {Or(m.Groups[1].Value)}"),
    ];

    public static bool IsArabic(HttpContext context) => context.Request.Cookies[Cookie] == "ar";

    public static string Text(HttpContext context, string english) => IsArabic(context) ? Lookup(english) ?? english : english;

    public static string Translate(string html) =>
        Attribute().Replace(TextNode().Replace(html, m => ">" + Swap(m.Groups[1].Value) + "<"),
            m => $"{m.Groups[1].Value}='{Swap(m.Groups[2].Value)}'");

    private static string Swap(string encoded)
    {
        var text = WebUtility.HtmlDecode(encoded);
        var trimmed = text.Trim();
        if (trimmed.Length == 0 || Lookup(trimmed) is not { } arabic) return encoded;
        int start = text.IndexOf(trimmed, StringComparison.Ordinal);
        return Escape(text[..start] + arabic + text[(start + trimmed.Length)..]);
    }

    // Escape only what HTML needs, so Arabic letters and symbols such as · stay readable in the source.
    private static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("'", "&#39;").Replace("\"", "&quot;");

    public static string? Lookup(string text)
    {
        if (Arabic.TryGetValue(text, out var exact)) return exact;
        if (Money().Match(text) is { Success: true } money) return money.Groups[1].Value + " ج.م";
        foreach (var (pattern, replace) in Rules)
            if (pattern.Match(text) is { Success: true } rule) return replace(rule);
        if (text.Contains(" · "))
        {
            var parts = text.Split(" · ");
            var swapped = parts.Select(part => Lookup(part) ?? part).ToArray();
            return swapped.SequenceEqual(parts) ? null : string.Join(" · ", swapped);
        }
        if (Count().Match(text) is { Success: true } count && Arabic.TryGetValue(count.Groups[2].Value, out var noun))
            return count.Groups[1].Value + " " + noun;
        foreach (var (english, arabic) in Prefixes)
            if (text.StartsWith(english, StringComparison.Ordinal))
                return arabic + (Lookup(text[english.Length..]) ?? text[english.Length..]);
        return null;
    }

    [GeneratedRegex(@">([^<>]+)<")]
    private static partial Regex TextNode();
    [GeneratedRegex(@"\b(aria-label|placeholder|title|data-confirm|alt)='([^']*)'")]
    private static partial Regex Attribute();
    [GeneratedRegex(@"^EGP ([\d,]+\.\d\d)$")]
    private static partial Regex Money();
    [GeneratedRegex(@"^(\d+) (\w+)$")]
    private static partial Regex Count();
}
