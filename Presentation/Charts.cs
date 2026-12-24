using System.Globalization;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

internal static class Charts
{
    public static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

    // One column per day; longer periods are added up by week or month so the columns stay readable.
    // The heading says which: "Sales by day", "Sales by week" or "Sales by month".
    public static string Columns(string what, DateOnly from, DateOnly to, IReadOnlyDictionary<DateOnly, decimal> amounts)
    {
        int days = to.DayNumber - from.DayNumber + 1;
        var section = $"<section class='chart'><h2>{Encode(what)} by {(days <= 31 ? "day" : days <= 200 ? "week" : "month")}</h2>";
        if (amounts.Values.Sum() == 0) return section + "<p>Nothing in these days yet.</p></section>";
        // A period of many years shows only the months from the first amount to the last.
        if (days > 1100) (from, to) = (amounts.Keys.Min(), amounts.Keys.Max());
        int step = days <= 31 ? 1 : 7;
        var columns = new List<(DateOnly Start, DateOnly End, decimal Amount)>();
        for (var start = from; start <= to;)
        {
            // Weeks are counted back from the last day, so the newest one is always a whole week.
            var next = days <= 200 ? start.AddDays(start == from && days % step > 0 ? days % step : step) : new DateOnly(start.Year, start.Month, 1).AddMonths(1);
            var end = next > to ? to : next.AddDays(-1);
            columns.Add((start, end, amounts.Where(a => a.Key >= start && a.Key <= end).Sum(a => a.Value)));
            start = next;
        }
        decimal top = Round(columns.Max(c => c.Amount));
        int every = (int)Math.Ceiling(columns.Count / 7.0);
        string Percent(decimal part) => (part * 100 / top).ToString("0.##", CultureInfo.InvariantCulture);
        string Text(decimal amount) => amount.ToString("#,0.##", CultureInfo.InvariantCulture);
        var bars = string.Concat(columns.Select((c, i) =>
        {
            var when = c.Start == c.End ? Day(c.Start) : $"{Day(c.Start)} – {Day(c.End)}";
            return $"<li tabindex='0'><span class='tip'><strong>{EGP(c.Amount)}</strong><span>{when}</span></span>" +
                $"<svg aria-hidden='true'>{(c.Amount == 0 ? "" : $"<rect x='4%' width='92%' y='{Percent(top - c.Amount)}%' height='{Percent(c.Amount)}%' rx='4'/>")}</svg>" +
                ((columns.Count - 1 - i) % every == 0 ? $"<small{((columns.Count - 1 - i) / every % 2 == 1 ? " class='spare'" : "")}>{Day(c.Start)}</small>" : "") + "</li>";
        }));
        return section + $"<div class='plot'><div class='grid top'><span>{Text(top)}</span></div><div class='grid middle'><span>{Text(top / 2)}</span></div><div class='grid base'><span>0</span></div><ol>{bars}</ol></div></section>";
    }

    // The next round number for the top of a chart: 1, 2 or 5 followed by zeros.
    private static decimal Round(decimal highest)
    {
        decimal unit = 1;
        while (unit * 10 <= highest) unit *= 10;
        return new[] { 1, 2, 5, 10 }.Select(n => n * unit).First(n => n >= highest);
    }

    // The average, large, and how many people gave each number of stars.
    public static string Stars(string title, Row row)
    {
        int count = row.Number("ratings_count");
        if (count == 0) return $"<section class='stars'><h2>{Encode(title)}</h2><p class='muted'>No ratings yet.</p></section>";
        var lines = new[] { "five", "four", "three", "two", "one" }.Select((name, i) =>
            $"<li><span>{5 - i} <b aria-hidden='true'>★</b></span><meter min='0' max='{count}' value='{row.Number(name + "_star")}' aria-hidden='true'></meter><span>{row.Number(name + "_star")}</span></li>");
        return $"<section class='stars'><h2>{Encode(title)}</h2><div><p><strong>{Number(row, "avg_rating"):0.0}</strong><span>{count} {(count == 1 ? "rating" : "ratings")}</span></p><ul>{string.Concat(lines)}</ul></div></section>";
    }
}
