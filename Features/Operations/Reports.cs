using System.Globalization;
using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

internal static class Reports
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/partner/reports", Partner).RequireAuthorization(p => p.RequireRole("Partner"));
        app.MapGet("/rider/reports", Rider).RequireAuthorization(p => p.RequireRole("Rider"));
        app.MapGet("/admin/reports", Admin).RequireAuthorization(p => p.RequireRole("Admin"));
    }

    private static string Chart(string title, List<Row> rows, string label, string key, bool currency)
    {
        if (rows.Count == 0) return Panel(title, "<p>No activity during these dates.</p>");
        var maximum = Math.Max(1m, rows.Max(row => Number(row, key)));
        return Panel(title, string.Concat(rows.Select(row =>
        {
            decimal value = Number(row, key);
            int percent = (int)Math.Round(value * 100 / maximum);
            var caption = currency ? EGP(value) : value.ToString("0");
            return $"<div class='bar'><span>{Encode(row.Text(label))}</span>" +
                $"<meter aria-label='{Encode(row.Text(label))}' value='{percent}' max='100'></meter><strong>{caption}</strong></div>";
        })));
    }

    private sealed record Period(DateOnly From, DateOnly To, DateOnly Day)
    {
        public static Period? Read(HttpContext c)
        {
            var today = Clock.Today;
            var q = c.Request.Query;
            if (!IsoDate(q.ContainsKey("from") ? q["from"].ToString() : today.AddDays(-29).ToString("yyyy-MM-dd"), out var from) ||
                !IsoDate(q.ContainsKey("to") ? q["to"].ToString() : today.ToString("yyyy-MM-dd"), out var to) || from > to ||
                !IsoDate(q.ContainsKey("day") ? q["day"].ToString() : today.ToString("yyyy-MM-dd"), out var day)) return null;
            return new(from, to, day);
        }

        private string Dates() => Input("From", "from", type: "date", extra: Value(From.ToString("yyyy-MM-dd"))) +
            Input("Through", "to", type: "date", extra: Value(To.ToString("yyyy-MM-dd")));

        public string Filter() => "<form method='get' class='filter-bar'>" + Dates() +
            Input("Revenue day", "day", type: "date", extra: Value(Day.ToString("yyyy-MM-dd"))) + "<button type='submit'>Update reports</button></form>";

        // The usual periods are one tap away; any other dates are behind the last button.
        public string Choices(string path)
        {
            var today = Clock.Today;
            var usual = new (string Label, int Days)[] { ("Today", 1), ("7 days", 7), ("30 days", 30), ("90 days", 90) };
            bool own = !usual.Any(u => Is(u.Days));
            bool Is(int days) => To == today && From == today.AddDays(1 - days);
            return "<div class='periods'><nav aria-label='Period'>" + string.Concat(usual.Select(u =>
                    $"<a href='{path}?from={today.AddDays(1 - u.Days):yyyy-MM-dd}&amp;to={today:yyyy-MM-dd}'{(Is(u.Days) ? " aria-current='true'" : "")}>{u.Label}</a>")) +
                $"</nav><details class='filters'><summary{(own ? " class='own'" : "")}>{Icon("calendar")}<span>{(own ? $"{Charts.Day(From)} – {Charts.Day(To)}" : "Other dates")}</span></summary>" +
                $"<form method='get' class='filter-box'>{Dates()}<button type='submit'>Show these dates</button></form></details></div>";
        }
    }

    private static IResult Invalid(HttpContext c, Html html) => html.Page(c, "Invalid dates",
        Notice("Choose valid dates with the start on or before the end.") + Link(c.Request.Path.ToString(), "Reset dates"), 400);

    private static async Task<IResult> Partner(HttpContext c, Html html, Database db)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        if (Period.Read(c) is not { } period) return Invalid(c, html);
        var ct = c.RequestAborted;
        var business = (await db.QueryAsync("SELECT * FROM dbo.h_MyBusiness(@id)", ct, Int("@id", UserId(c)))).SingleOrDefault();
        if (business is null) return Results.Redirect("/partner");
        int id = business.Number("business_id");
        var daily = await db.QueryAsync("""
            SELECT CAST(o.order_date AS date) AS day, SUM(s.total_price) AS amount, COUNT(*) AS orders
            FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id = s.order_id
            WHERE s.business_id = @id AND s.status <> 'Cancelled' AND CAST(o.order_date AS date) BETWEEN @from AND @to GROUP BY CAST(o.order_date AS date)
            """, ct, Int("@id", id), Date("@from", period.From), Date("@to", period.To));
        var sold = await db.QueryAsync("""
            SELECT r.product_name, r.units_sold, r.revenue_per_product, p.name_ar AS product_name_ar, p.image
            FROM dbo.BusinessSalesReport(@id, @from, @to) r OUTER APPLY (SELECT TOP 1 name_ar, image FROM dbo.Product WHERE business_id = @id AND name = r.product_name) p
            WHERE r.units_sold > 0 ORDER BY r.revenue_per_product DESC, r.product_name
            """, ct, Int("@id", id), Date("@from", period.From), Date("@to", period.To));
        var ratings = (await db.QueryAsync("SELECT *, number_of_feedbacks AS ratings_count FROM dbo.BusinessFeedbackOverview(@id)", ct, Int("@id", id))).Single();
        var reviews = await db.QueryAsync("""
            SELECT TOP 6 f.rating, f.headline, f.description, f.feedback_date FROM dbo.Feedback f JOIN dbo.SubOrder s ON s.suborder_id = f.suborder_id
            WHERE s.business_id = @id ORDER BY f.feedback_date DESC, f.feedback_id DESC
            """, ct, Int("@id", id));
        decimal sales = daily.Sum(d => Number(d, "amount"));
        int orders = daily.Sum(d => d.Number("orders"));
        decimal best = Math.Max(1, sold.Select(r => Number(r, "revenue_per_product")).DefaultIfEmpty().Max());
        var sellers = string.Concat(sold.Select(r => $"<li>{Shop.Plate(r, "plate small")}<span class='seller'><strong>{Encode(Name(c, r, "product_name"))}</strong><small>{r.Number("units_sold")} sold</small>" +
            $"<meter min='0' max='{best.ToString(CultureInfo.InvariantCulture)}' value='{Number(r, "revenue_per_product").ToString(CultureInfo.InvariantCulture)}' aria-hidden='true'></meter></span><strong>{EGP(Number(r, "revenue_per_product"))}</strong></li>"));
        return html.Page(c, "Reports", "<div class='page-bar'><h1>Reports</h1>" + period.Choices("/partner/reports") + "</div>" +
            Total("Sales", sales, ("Orders", orders.ToString()), ("Items sold", sold.Sum(r => r.Number("units_sold")).ToString()), ("Average order", EGP(orders == 0 ? 0 : sales / orders))) +
            Charts.Columns("Sales", period.From, period.To, daily.ToDictionary(d => DateOnly.FromDateTime((DateTime)d["day"]!), d => Number(d, "amount"))) +
            "<div class='report-columns'><section class='sellers'><h2>Best sellers</h2>" + (sold.Count == 0 ? "<p class='muted'>Nothing was sold in these days.</p>" : $"<ol>{sellers}</ol>") + "</section>" +
            "<div>" + Charts.Stars("Customer reviews", ratings) + string.Concat(reviews.Select(Shop.ReviewCard)) + "</div></div>");
    }

    // The one number that matters, large, with the numbers it is made of beside it.
    private static string Total(string label, decimal amount, params (string Label, string Value)[] parts) =>
        $"<section class='total'><div><span>{Encode(label)}</span><strong>{EGP(amount)}</strong></div><dl class='store-numbers'>" +
        string.Concat(parts.Select(p => $"<div><dt>{Encode(p.Label)}</dt><dd>{Encode(p.Value)}</dd></div>")) + "</dl></section>";

    private static async Task<IResult> Rider(HttpContext c, Html html, Database db)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        if (Period.Read(c) is not { } period) return Invalid(c, html);
        var ct = c.RequestAborted;
        int id = UserId(c);
        var earnings = (await db.QueryAsync("SELECT * FROM dbo.My_Earnings(@id, @from, @to)", ct, Int("@id", id), Date("@from", period.From), Date("@to", period.To))).Single();
        var ratings = (await db.QueryAsync("SELECT * FROM dbo.My_Rating_Summary(@id)", ct, Int("@id", id))).Single();
        var trips = await db.QueryAsync("""
            SELECT h.*, b.name_ar AS business_name_ar, b.image, CASE WHEN h.status = 'Delivered' THEN CAST(s.delivery_fee * 0.80 AS decimal(10,2)) ELSE 0 END AS earned
            FROM dbo.My_Delivery_History(@id, @from, @to) h JOIN dbo.Delivery d ON d.delivery_id = h.delivery_id
            JOIN dbo.SubOrder s ON s.suborder_id = d.suborder_id JOIN dbo.Business b ON b.business_id = s.business_id ORDER BY h.assigned_at DESC
            """, ct, Int("@id", id), Date("@from", period.From), Date("@to", period.To));
        var daily = await db.QueryAsync("""
            SELECT CAST(d.delivered_at AS date) AS day, CAST(SUM(s.delivery_fee) * 0.80 AS decimal(12,2)) AS amount
            FROM dbo.Delivery d JOIN dbo.SubOrder s ON s.suborder_id = d.suborder_id
            WHERE d.rider_id = @id AND s.status = 'Delivered' AND CAST(d.delivered_at AS date) BETWEEN @from AND @to GROUP BY CAST(d.delivered_at AS date)
            """, ct, Int("@id", id), Date("@from", period.From), Date("@to", period.To));
        var minutes = trips.Where(r => r["tracking_time"] is not null).Select(r => r.Number("tracking_time")).ToList();
        var list = string.Concat(trips.Select(t => $"<li class='sale'><span class='pile'>{Shop.Plate(t, "plate small")}</span>" +
            $"<span class='sale-text'><strong>{Encode(Name(c, t, "business_name"))}</strong><span><span>Order {t.Number("order_id")}</span>{(t["tracking_time"] is null ? "" : $"<span>{t.Number("tracking_time")} min</span>")}</span>" +
            $"<small>{Encode(Format(t["delivered_at"] ?? t["assigned_at"]))}</small></span>{Workspaces.Status(t.Text("status"))}<strong class='sum-end'>{EGP(Number(t, "earned"))}</strong></li>"));
        return html.Page(c, "Earnings", "<div class='page-bar'><h1>Earnings</h1>" + period.Choices("/rider/reports") + "</div>" +
            Total("You earned", Number(earnings, "total_earnings"), ("Deliveries", earnings.Text("completed_deliveries")), ("Delivery fees", EGP(Number(earnings, "total_delivery_fees"))),
                ("Average time", minutes.Count == 0 ? "—" : $"{minutes.Average():0} min")) +
            Charts.Columns("Earnings", period.From, period.To, daily.ToDictionary(d => DateOnly.FromDateTime((DateTime)d["day"]!), d => Number(d, "amount"))) +
            "<div class='report-columns'><section class='trips'><h2>Your trips</h2>" + (trips.Count == 0 ? "<p class='muted'>No trips in these days.</p>" : $"<ul>{list}</ul>") + "</section>" +
            "<div>" + Charts.Stars("Customer ratings", ratings) + "</div></div>");
    }

    private static async Task<IResult> Admin(HttpContext c, Html html, Database db)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        if (Period.Read(c) is not { } period) return Invalid(c, html);
        var ct = c.RequestAborted;
        var zones = await db.QueryAsync("""
            SELECT b.zone_name, b.business_count, o.number_of_orders, o.avg_order_total, o.platform_commission,
                   d.delivery_count, d.avg_tracking_time
            FROM dbo.BusinessesPerZone b JOIN dbo.ZoneDeliveryPerformance d ON d.zone_id = b.zone_id
            CROSS APPLY dbo.ZoneOrderReport(b.zone_id, @from, @to) o
            ORDER BY o.number_of_orders DESC, b.zone_name;
            """, ct, Date("@from", period.From), Date("@to", period.To));
        var revenue = await db.QueryAsync("SELECT * FROM dbo.Daily_Revenue_Report(@day) ORDER BY zone_name, business_type", ct, Date("@day", period.Day));
        var topRiders = await db.QueryAsync("SELECT * FROM dbo.TopRiders(@from, @to) ORDER BY rider_rank", ct, Date("@from", period.From), Date("@to", period.To));
        var riders = await db.QueryAsync("SELECT * FROM dbo.RiderPerformanceSummary ORDER BY completed_deliveries, avg_rating, rider_name", ct);
        var products = await db.QueryAsync("SELECT * FROM dbo.TopSellingProducts ORDER BY units_sold DESC, product_id", ct);
        // A Super Admin follows every admin; a Zone Admin sees only their own actions.
        var audit = await db.QueryAsync("""
            SELECT TOP 25 a.happened_at, u.username AS admin, a.action, a.details FROM dbo.AdminAudit a
            JOIN dbo.Users u ON u.user_id = a.admin_id
            WHERE dbo.h_IsSuperAdmin(@id) = 1 OR a.admin_id = @id ORDER BY a.audit_id DESC
            """, ct, Int("@id", UserId(c)));
        var ratings = await db.QueryAsync("SELECT * FROM dbo.BusinessRatingsSummary ORDER BY CASE WHEN avg_rating IS NULL THEN 1 ELSE 0 END, avg_rating DESC, business_name", ct);
        return html.Page(c, "Platform reports", Heading("Platform reports", "Compare zones, revenue, rider performance and the marketplace catalog.") + period.Filter() +
            Chart("Orders by zone", zones, "zone_name", "number_of_orders", false) +
            Table("Zone comparison · order metrics for selected period", zones, ("zone_name", "Zone"), ("business_count", "Active businesses"),
                ("number_of_orders", "Orders"), ("avg_order_total", "Average order (EGP)"), ("platform_commission", "Commission (EGP)"),
                ("delivery_count", "Deliveries (all time)"), ("avg_tracking_time", "Avg. minutes (all time)")) +
            Workspaces.Metric("Commission for selected day", EGP(revenue.Sum(r => Number(r, "platform_commission")))) +
            Table("Daily revenue", revenue, ("zone_name", "Zone"), ("business_type", "Type"), ("number_of_suborders", "Order parts"),
                ("gross_sales", "Gross sales (EGP)"), ("delivery_fees", "Delivery fees (EGP)"), ("platform_commission", "Commission (EGP)")) +
            Table("Top riders for selected period", topRiders, ("rider_rank", "Rank"), ("rider_name", "Rider"), ("completed_delivery_count", "Completed")) +
            Table("Rider performance · all time", riders, ("rider_name", "Rider"), ("zone_name", "Zone"), ("completed_deliveries", "Completed"), ("avg_rating", "Average rating")) +
            Table("Top-selling products", products, ("product_name", "Product"), ("business_name", "Business"), ("business_type", "Type"),
                ("units_sold", "Units sold"), ("total_revenue", "Revenue (EGP)")) +
            Table("Business ratings", ratings, ("business_name", "Business"), ("avg_rating", "Average rating"), ("ratings_count", "Ratings")) +
            Table("Admin activity · latest 25", audit, ("happened_at", "When"), ("admin", "Admin"), ("action", "Action"), ("details", "Details")));
    }
}
