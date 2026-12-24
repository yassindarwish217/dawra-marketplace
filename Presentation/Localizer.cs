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

    // Arabic without hamza, and with ه for ة and ي for ى, the way most people type it in a search box.
    public static string Plain(string text) =>
        text.Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ى', 'ي').Replace('ة', 'ه');

    // Food types are stored in English, so an Arabic search such as "حلويات" is turned back into "Desserts".
    public static string KindsNamed(string arabic) =>
        string.Join('|', Arabic.Where(entry => entry.Key.Length <= 20 && Plain(entry.Value).Contains(Plain(arabic), StringComparison.Ordinal)).Select(entry => entry.Key));

    // The English word behind an Arabic one, so "حلويات" typed as a menu section joins "Desserts". Other words stay as typed.
    public static string English(string arabic, IEnumerable<string> known) =>
        known.FirstOrDefault(word => Arabic.GetValueOrDefault(word) == arabic) ?? Arabic.FirstOrDefault(entry => entry.Value == arabic).Key ?? arabic;

    private static readonly string[] Months = ["يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"];
    // "16 Dec 2028" becomes "16 ديسمبر 2028" (Egyptian apps keep Western digits).
    private static string MonthOf(string abbreviation) =>
        DateTime.TryParseExact(abbreviation, "MMM", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
            ? Months[d.Month - 1] : abbreviation;
    private static string Date(string text) =>
        DateTime.TryParseExact(text, "d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
            ? $"{d.Day} {Months[d.Month - 1]} {d.Year}" : text;
    // Arabic has its own words for one, two, 3 to 10, and more.
    private static string Number(Match m, string one, string two, string few, string many) =>
        int.TryParse(m.Groups[1].Value, out var n) ? n switch { 1 => one, 2 => two, >= 3 and <= 10 => $"{n} {few}", _ => $"{n} {many}" } : m.Value;

    private static readonly (Regex Pattern, Func<Match, string> Replace)[] Rules =
    [
        (new(@"^Est\. (\d+) min$"), m => $"حوالي {m.Groups[1].Value} دقيقة"),
        (new(@"^(\d+) min$"), m => $"{m.Groups[1].Value} دقيقة"),
        (new(@"^Save up to (EGP [\d.,]+)$"), m => $"وفّر حتى {Or(m.Groups[1].Value)}"),
        (new(@"^(\d+) × (EGP [\d.,]+)$"), m => $"{m.Groups[1].Value} × {Or(m.Groups[2].Value)}"),
        (new(@"^Hours (\d\d:\d\d) to (\d\d:\d\d)$"), m => $"من {m.Groups[1].Value} إلى {m.Groups[2].Value}"),
        (new(@"^Cancel order (\d+)\? This cannot be undone\.$"), m => $"إلغاء الطلب {m.Groups[1].Value}؟ لا يمكن التراجع عن ذلك."),
        (new(@"^Cancel order (\d+)\? This cannot be undone\. (EGP [\d.,]+) will be refunded(\. It .+)$"),
            m => $"إلغاء الطلب {m.Groups[1].Value}؟ لا يمكن التراجع عن ذلك. المبلغ المسترد {Or(m.Groups[2].Value)}{Or(m.Groups[3].Value)}"),
        (new(@"^(.+) is sold out\.?$"), m => $"نفد {m.Groups[1].Value}"),
        (new(@"^(\d+) left$"), m => $"متبقي {m.Groups[1].Value}"),
        (new(@"^(\d+) sold$"), m => $"اتباع {m.Groups[1].Value}"),
        (new(@"^(\d+) ratings?$"), m => Number(m, "تقييم واحد", "تقييمان", "تقييمات", "تقييمًا")),
        (new(@"^(\d+) days$"), m => Number(m, "يوم واحد", "يومان", "أيام", "يومًا")),
        (new(@"^(\d{1,2}) ([A-Z][a-z]{2})$"), m => $"{m.Groups[1].Value} {MonthOf(m.Groups[2].Value)}"),
        (new(@"^(\d{1,2} [A-Z][a-z]{2}) – (\d{1,2} [A-Z][a-z]{2})$"), m => $"{Or(m.Groups[1].Value)} – {Or(m.Groups[2].Value)}"),
        (new(@"^Save stock of (.+)$"), m => $"حفظ كمية {m.Groups[1].Value}"),
        (new(@"^Only (\d+) left$"), m => $"متبقي {m.Groups[1].Value} فقط"),
        (new(@"^([\d.]+)% off$"), m => $"خصم {m.Groups[1].Value}%"),
        (new(@"^(EGP [\d.,]+) off$"), m => $"خصم {Or(m.Groups[1].Value)}"),
        (new(@"^([A-Z][a-z]{2}) (\d{1,2}), (\d\d:\d\d)$"), m => $"{m.Groups[2].Value} {MonthOf(m.Groups[1].Value)}، {m.Groups[3].Value}"),
        (new(@"^Use by (.+)$"), m => $"صالحة حتى {Date(m.Groups[1].Value)}"),
        (new(@"^(\d{1,2} [A-Z][a-z]{2} \d{4})(, \d\d:\d\d)?$"), m => Date(m.Groups[1].Value) + m.Groups[2].Value.Replace(",", "،")),
        (new(@"^(\d+) reviews?$"), m => Number(m, "تقييم واحد", "تقييمان", "تقييمات", "تقييمًا")),
        (new(@"^(\d+) open$"), m => $"{m.Groups[1].Value} مفتوح"),
        (new(@"^(\d+) waiting$"), m => $"{m.Groups[1].Value} في الانتظار"),
        (new(@"^(\d+) riders?$"), m => $"{m.Groups[1].Value} مندوب"),
        (new(@"^(.+): (\d+) open, (\d+) waiting, (\d+) riders?, (.+)$"),
            m => $"{Or(m.Groups[1].Value)}: {m.Groups[2].Value} مفتوح، {m.Groups[3].Value} في الانتظار، {m.Groups[4].Value} مندوب، {Or(m.Groups[5].Value)}"),
        (new(@"^(\d+) stores?$"), m => Number(m, "متجر واحد", "متجران", "متاجر", "متجرًا")),
        (new(@"^(\d+) orders?$"), m => Number(m, "طلب واحد", "طلبان", "طلبات", "طلبًا")),
        (new(@"^(\d+) products?$"), m => Number(m, "منتج واحد", "منتجان", "منتجات", "منتجًا")),
        (new(@"^One less (.+)$"), m => $"قلّل {m.Groups[1].Value}"),
        (new(@"^One more (.+)$"), m => $"زوّد {m.Groups[1].Value}"),
        (new(@"^Add (.+) to cart$"), m => $"أضف {m.Groups[1].Value} إلى السلة"),
        (new(@"^Closed, opens at (\d\d:\d\d)$"), m => $"مغلق، يفتح الساعة {m.Groups[1].Value}"),
        (new(@"^Remove (.+) from this business\?$"), m => $"حذف {m.Groups[1].Value} من المتجر؟"),
        (new(@"^Remove phone (.+)$"), m => $"حذف الرقم {m.Groups[1].Value}"),
        (new(@"^Remove (.+)$"), m => $"حذف {m.Groups[1].Value}"),
        (new(@"^Progress: (.+)$"), m => $"مرحلة الطلب: {Or(m.Groups[1].Value)}"),
        (new(@"^(\d{1,2}) ([A-Z][a-z]{2}), (\d\d:\d\d)$"), m => $"{m.Groups[1].Value} {MonthOf(m.Groups[2].Value)}، {m.Groups[3].Value}"),
        (new(@"^Estimated arrival (.+)$"), m => $"الوصول المتوقع {Or(m.Groups[1].Value)}"),
        (new(@"^In about (\d+) min$"), m => $"خلال {m.Groups[1].Value} دقيقة تقريبًا"),
        (new(@"^The business promises (\d+) min and this zone's real average is (\d+) min, so we use the longer one\.$"),
            m => $"يَعِد المتجر بـ {m.Groups[1].Value} دقيقة، ومتوسط التوصيل الفعلي في هذه المنطقة {m.Groups[2].Value} دقيقة، لذلك نعتمد الأطول."),
        (new(@"^Based on the business's (\d+)-minute delivery time\.$"), m => $"بناءً على وقت التوصيل الذي يحدده المتجر: {m.Groups[1].Value} دقيقة."),
        (new(@"^Picked up at (\d\d:\d\d); deliveries in this zone take (\d+) min on average from pickup\.$"),
            m => $"تم الاستلام الساعة {m.Groups[1].Value}، والتوصيل في هذه المنطقة يستغرق {m.Groups[2].Value} دقيقة في المتوسط من وقت الاستلام."),
        (new(@"^Picked up at (\d\d:\d\d); based on the business's (\d+)-minute delivery time\.$"),
            m => $"تم الاستلام الساعة {m.Groups[1].Value}، بناءً على وقت التوصيل الذي يحدده المتجر: {m.Groups[2].Value} دقيقة."),
        (new(@"^−(EGP [\d,]+\.\d\d)$"), m => "−" + Or(m.Groups[1].Value)),
        (new(@"^1 star$"), _ => "نجمة واحدة"),
        (new(@"^2 stars$"), _ => "نجمتان"),
        (new(@"^(\d+) stars$"), m => $"{m.Groups[1].Value} نجوم"),
        // Back links point the other way in a right-to-left page.
        (new(@"^← (.+)$"), m => "→ " + Or(m.Groups[1].Value)),
        (new(@"^· (.+)$"), m => "· " + Or(m.Groups[1].Value)),
    ];

    public static bool IsArabic(HttpContext context) => context.Request.Cookies[Cookie] == "ar";

    public static string Text(HttpContext context, string english) => IsArabic(context) ? Lookup(english) ?? english : english;

    public static string Translate(string html) =>
        Attribute().Replace(TextNode().Replace(html, m => InTextArea(html, m.Index) ? m.Value : ">" + Swap(m.Groups[1].Value, Isolatable(html, m.Index)) + "<"),
            m => $"{m.Groups[1].Value}='{Swap(m.Groups[2].Value)}'");

    // What a person wrote in a text box goes back to the database when they save, so it is never translated.
    private static bool InTextArea(string html, int index) =>
        html.LastIndexOf('<', index) is >= 0 and var open && html.AsSpan(open + 1).StartsWith("textarea", StringComparison.OrdinalIgnoreCase);

    // English data (names, addresses) inside an Arabic page is wrapped in <bdi> so "18 Road 9" keeps its order.
    // Text that cannot hold markup (titles, options, scripts, styles, text areas, drawing labels) is left alone.
    private static bool Isolatable(string html, int index)
    {
        int open = html.LastIndexOf('<', index);
        if (open < 0) return false;
        var tag = html.AsSpan(open + 1, Math.Min(10, index - open));
        foreach (var name in (string[])["title", "option", "text", "script", "style"])
            if (tag.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    private static string Swap(string encoded, bool isolate = false)
    {
        var text = WebUtility.HtmlDecode(encoded);
        var trimmed = text.Trim();
        if (trimmed.Length == 0) return encoded;
        if (Lookup(trimmed) is not { } arabic)
            return isolate && Latin().IsMatch(trimmed) ? encoded.Replace(encoded.Trim(), "<bdi>" + encoded.Trim() + "</bdi>") : encoded;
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
    [GeneratedRegex(@"\b(aria-label|data-label|placeholder|title|data-confirm|data-live-text|data-live-button|alt)='([^']*)'")]
    private static partial Regex Attribute();
    [GeneratedRegex(@"^EGP ([\d,]+\.\d\d)$")]
    private static partial Regex Money();
    [GeneratedRegex(@"^(\d+) (\w+)$")]
    private static partial Regex Count();
    [GeneratedRegex(@"[A-Za-z]")]
    private static partial Regex Latin();
}
