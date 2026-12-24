using static Marketplace.Html;
using static Marketplace.Database;

namespace Marketplace;

public static class Workspaces
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/home", (HttpContext context) =>
            Results.Redirect("/" + Roles.Single(context.User.IsInRole).ToLowerInvariant())).RequireAuthorization();
        app.MapGet("/admin", Admin).RequireAuthorization(policy => policy.RequireRole("Admin"));
        app.MapPost("/admin/approval", Approval).RequireAuthorization(policy => policy.RequireRole("Admin"));
        app.MapGet("/customer", Customer).RequireAuthorization(policy => policy.RequireRole("Customer"));
        app.MapPost("/customer/address", Address).RequireAuthorization(policy => policy.RequireRole("Customer"));
    }

    private static string Dashboard(string name, string subtitle, string links) =>
        $"<div class='dashboard'>{Heading(name, subtitle)}<div class='actions'>{links}</div></div>";

    private static IResult Setup(HttpContext context, Html html) => html.Page(context, "Connect the database",
        Heading("Database connection required", "Configure the SQL Server connection, then reopen the workspace."), 503);

    private static string Flash(HttpContext context, IReadOnlyDictionary<string, string> messages)
    {
        var key = context.Request.Query["result"].ToString();
        if (messages.TryGetValue(key, out var message)) return Notice(message, true);
        return int.TryParse(key, out var code) && code < 0 ? Notice(Messages.For(context.Request.Query["about"].ToString(), code)) : "";
    }

    private static IResult Result(string route, int code, string success) => Flow.Done(route, code, success);

    private static async Task<IResult> Admin(HttpContext context, Html html, Database db)
    {
        if (!db.IsConfigured) return Setup(context, html);
        var ct = context.RequestAborted;
        var profile = (await db.QueryAsync("SELECT * FROM dbo.h_AdminProfile(@id)", ct, Int("@id", UserId(context)))).SingleOrDefault();
        if (profile is null) return Results.Redirect("/denied");
        var snapshot = (await db.QueryAsync("SELECT * FROM dbo.Platform_Health_Snapshot()", ct)).SingleOrDefault();
        var discrepancies = await db.QueryAsync("SELECT * FROM dbo.Reconcile_Order_Totals() ORDER BY order_id", ct);
        var pending = await db.QueryAsync("""
            SELECT * FROM dbo.PendingBusinessApprovals
            WHERE @is_super = 1 OR zone_name = @zone
            ORDER BY business_name;
            """, ct, Flag("@is_super", profile.Text("role") == "Super Admin"), Text("@zone", profile.Text("zone_name"), 50));
        var cards = string.Concat(pending.Select(b => $"<article class='panel'><h3>{Encode(b.Text("business_name"))}</h3>" +
            $"<p>{Encode(b.Text("business_type"))} · {Encode(b.Text("zone_name"))} · {Encode(b.Text("partner_name"))}</p><div class='actions'>" +
            html.Post(context, "/admin/approval", Hidden("business_id", b.Text("business_id")) + Hidden("action", "approve"), "Approve") +
            html.Post(context, "/admin/approval", Hidden("business_id", b.Text("business_id")) + Hidden("action", "reject"), "Reject", "Reject this application? The partner can apply again.") + "</div></article>"));
        var metrics = new (string Key, string Label)[] { ("active_businesses", "Active businesses"), ("available_riders", "Available riders"),
            ("orders_today", "Orders today"), ("avg_delivery_time_today", "Avg. delivery minutes"), ("low_ratings_today", "Low ratings today") };
        var queue = await db.QueryAsync("""
            SELECT s.order_id, b.name AS business_name, s.status, z.zone_name,
                   DATEDIFF(minute,o.order_date,GETDATE()) AS minutes_open
            FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id=s.order_id
            JOIN dbo.Business b ON b.business_id=s.business_id
            JOIN dbo.Zone z ON z.zone_id=b.zone_id
            WHERE s.status IN ('Placed','Accepted','Assigned','Picked Up') AND dbo.h_AdminCanManageBusiness(@id,b.business_id)=1
            ORDER BY o.order_date, s.suborder_id
            """, ct, Int("@id", UserId(context)));
        var zones = await db.QueryAsync("""
            SELECT z.zone_id, z.zone_name,
                   (SELECT COUNT(*) FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id = s.order_id
                    WHERE o.zone_id = z.zone_id AND s.status IN ('Placed','Accepted','Assigned','Picked Up')) AS open_parts,
                   (SELECT COUNT(*) FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id = s.order_id
                    WHERE o.zone_id = z.zone_id AND s.status = 'Accepted') AS waiting,
                   (SELECT COUNT(*) FROM dbo.Rider r JOIN dbo.Users u ON u.user_id = r.rider_id
                    WHERE r.zone_id = z.zone_id AND r.is_available = 1 AND u.account_status = 'Active') AS riders
            FROM dbo.Zone z ORDER BY z.zone_id
            """, ct);
        var content = Dashboard("Operations",
            profile.Text("zone_name").Length > 0 ? "Managing " + profile.Text("zone_name") : "Marketplace overview",
            Link("/admin/manage", "Manage marketplace", "button") + Link("/admin/reports", "Platform reports") +
            (profile.Text("role") == "Super Admin" ? Link("/admin/users", "User directory") : "")) +
            Flash(context, new Dictionary<string, string> { ["approved"] = "Business approved.", ["rejected"] = "Business rejected." }) +
            "<section aria-labelledby='health'><h2 id='health'>Platform health today</h2><div class='metric-grid'>" +
            string.Concat(metrics.Select(m => Metric(m.Label, snapshot?.GetValueOrDefault(m.Key) is decimal minutes ? $"{minutes:0}" : Format(snapshot?.GetValueOrDefault(m.Key))))) + "</div></section>" +
            ZoneMap(zones) +
            (discrepancies.Count == 0 ? Notice("All order totals reconcile.", true) : Notice("Some order totals do not match. Review the discrepancies below.") +
                Table("Order discrepancies", discrepancies, ("order_id", "Order"), ("expected_total", "Expected"), ("order_total", "Recorded"), ("payment_amount", "Paid"))) +
            "<section aria-labelledby='approvals'><h2 id='approvals'>Pending business approvals</h2>" +
            (cards.Length == 0 ? "<p class='muted'>There are no businesses waiting for your review.</p>" : $"<div class='role-grid'>{cards}</div>") + "</section>";
        content += Table("Live order queue", queue, ("order_id", "Order"), ("business_name", "Store"),
            ("zone_name", "Zone"), ("status", "Stage"), ("minutes_open", "Minutes since checkout"));
        return html.Page(context, "Admin workspace", content);
    }

    // A schematic Cairo map: each zone is a lantern sized by open orders and colored by rider cover.
    private static readonly Dictionary<string, (int X, int Y)> Places = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Zamalek"] = (205, 118), ["Heliopolis"] = (330, 70), ["New Cairo"] = (385, 205), ["Maadi"] = (230, 238),
    };

    // Free places west of the Nile for zones added later. Once they are full, a zone is only in the list beside the map.
    private static readonly (int X, int Y)[] Spare = [(45, 60), (45, 130), (45, 200), (45, 265), (115, 95), (115, 165), (115, 235)];

    private static string ZoneMap(List<Row> zones)
    {
        int spare = 0;
        var marks = string.Concat(zones.Select(z =>
        {
            var name = z.Text("zone_name");
            if (!Places.TryGetValue(name, out var at))
            {
                if (spare == Spare.Length) return "";
                at = Spare[spare++];
                if (name.Length > 12) name = name[..11] + "…";
            }
            var (x, y) = at;
            int open = z.Number("open_parts"), waiting = z.Number("waiting"), riders = z.Number("riders");
            var health = riders == 0 && open > 0 ? "alert" : waiting > riders ? "strain" : open == 0 ? "quiet" : "ok";
            var label = health switch { "alert" => "No riders online", "strain" => "Needs riders", "quiet" => "Quiet", _ => "Covered" };
            int r = Math.Min(34, 12 + open * 4);
            return $"<g class='zone {health}' role='listitem' aria-label='{Encode(z.Text("zone_name"))}: {open} open, {waiting} waiting, {riders} {(riders == 1 ? "rider" : "riders")}, {label}'>" +
                $"<circle class='glow' cx='{x}' cy='{y}' r='{r + 10}'/><circle cx='{x}' cy='{y}' r='{r}'/>" +
                $"<text x='{x}' y='{y + r + 18}' class='zone-name'>{Encode(name)}</text>" +
                $"<text x='{x}' y='{y + 5}' class='zone-count'>{open}</text></g>";
        }));
        var legend = string.Concat(zones.Select(z =>
            $"<li><strong>{Encode(z.Text("zone_name"))}</strong> <span>{z.Number("open_parts")} open</span> · " +
            $"<span>{z.Number("waiting")} waiting</span> · <span>{z.Number("riders")} {(z.Number("riders") == 1 ? "rider" : "riders")}</span></li>"));
        return "<section class='panel zone-map' aria-labelledby='zone-map-title'><h2 id='zone-map-title'>Zone health</h2>" +
            "<p class='muted'>Circle size shows open orders. Teal: riders cover the zone. Amber: orders are waiting for riders. Red: no rider online.</p>" +
            "<div class='map-wrap'><svg viewBox='0 0 460 310' role='list' aria-label='Zone health map'>" +
            "<path class='nile' d='M150 0 C 170 60, 190 90, 180 130 S 170 200, 195 250 S 215 300, 205 310'/>" +
            "<path class='island' d='M190 100 q 12 18 2 44 q -14 -16 -2 -44z'/>" +
            marks + "</svg><ul class='zone-legend'>" + legend + "</ul></div></section>";
    }

    private static async Task<IResult> Approval(HttpContext context, Database db)
    {
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var action = form["action"].ToString();
        if (action is not ("approve" or "reject") || !int.TryParse(form["business_id"], out int id) || id <= 0)
            return Result("/admin", -1, action == "reject" ? "rejected" : "approved");
        var code = await db.ExecuteAsync(action == "approve" ? "dbo.Approve_Business" : "dbo.Reject_Business", context.RequestAborted,
            Int("@business_id", id), Int("@admin_id", UserId(context)));
        return Result("/admin", code, action == "approve" ? "approved" : "rejected");
    }

    private static async Task<IResult> Customer(HttpContext context, Html html, Database db)
    {
        if (!db.IsConfigured) return Setup(context, html);
        var ct = context.RequestAborted;
        int id = UserId(context);
        var profile = (await db.QueryAsync("SELECT * FROM dbo.h_CustomerProfile(@id)", ct, Int("@id", id))).SingleOrDefault();
        if (profile is null || profile.Text("account_status") != "Active") return Results.Redirect("/denied");
        context.Items["ShopProfile"] = profile;
        var orders = await db.QueryAsync("SELECT TOP 5 * FROM dbo.My_Order_History(@id) ORDER BY order_date DESC, order_id DESC",
            ct, Int("@id", id));
        var vouchers = await db.QueryAsync("SELECT * FROM dbo.h_MyVouchers(@id) ORDER BY expiry_date", ct, Int("@id", id));
        string Row(string url, string icon, string label, string detail) =>
            $"<a href='{url}'>{Icon(icon)}<span><strong>{Encode(label)}</strong>{(detail.Length > 0 ? $"<small>{Encode(detail)}</small>" : "")}</span></a>";
        var content = Heading(profile.Text("customer_name")) + "<div class='account'><div>" +
            $"<div class='wallet'><span>Wallet balance</span><strong>{Flow.EGP(Flow.Number(profile, "wallet_balance"))}</strong></div>" +
            "<nav class='account-links' aria-label='Account'>" +
            Row("/shop/addresses", "pin", "Addresses", profile.Text("active_address") is { Length: > 0 } label ? label : "Add an address") +
            Row("/shop/favorites", "heart", "Favorites", "") + Row("/shop/cards", "card", "Saved cards", "") +
            Row("/account/password", "key", "Password", "") + "</nav>" +
            html.Post(context, "/logout", "", "Log out", formClass: "log-out") + "</div><div><section><h2>Recent orders</h2><div class='order-list'>";
        foreach (var order in orders) content += OrderCard(order);
        if (orders.Count == 0) content += "<p class='muted'>Your first order will appear here.</p>";
        content += "</div>" + (orders.Count > 0 ? Link("/shop/orders", "All orders", "text-link") : "") + "</section><section><h2>Your vouchers</h2><div class='tickets'>";
        if (vouchers.Count == 0) content += "<p class='muted'>No unused vouchers.</p>";
        foreach (var voucher in vouchers)
        {
            var value = voucher.Flag("is_percentage") ? $"{Flow.Number(voucher,"amount"):0.##}%" : Flow.EGP(Flow.Number(voucher,"amount"));
            content += $"<article class='ticket'><h3>{value} off</h3><strong>{Encode(voucher.Text("promo_code"))}</strong>" +
                $"<small>Use by {Encode(Format(voucher["expiry_date"]))}</small></article>";
        }
        content += "</div></section></div></div>";
        return html.Page(context, "Customer workspace", content);
    }

    private static async Task<IResult> Address(HttpContext context, Database db)
    {
        int user = UserId(context);
        var ct = context.RequestAborted;
        var form = await context.Request.ReadFormAsync(ct);
        var profile = await db.QueryAsync("SELECT customer_id FROM dbo.h_CustomerProfile(@id) WHERE account_status='Active'", ct, Int("@id", user));
        if (profile.Count == 0) return Results.Redirect("/denied");
        var action = form["action"].ToString();
        int code;
        if (action == "add")
        {
            var description = form["description"].ToString().Trim();
            if (description.Length is < 1 or > 150 || !int.TryParse(form["zone_id"], out int zone) || zone <= 0)
                return Result("/shop/addresses", -1, "added");
            code = await db.ExecuteAsync("dbo.Add_Customer_Address", ct, Int("@customer_id", user), Text("@description", description, 150), Int("@zone_id", zone));
            return Result("/shop/addresses", code, "added");
        }
        if (!int.TryParse(form["address_id"], out int address) || address <= 0) return Result("/shop/addresses", -1, action == "delete" ? "deleted" : "active");
        if (action == "activate")
        {
            code = await db.ExecuteAsync("dbo.Change_Active_Address", ct, Int("@customer_id", user), Int("@new_address_id", address));
            return Result("/shop/addresses", code, "active");
        }
        if (action == "delete")
        {
            code = await db.ExecuteAsync("dbo.Update_Delete_Customer_Address", ct, Int("@customer_id", user), Int("@address_id", address),
                Text("@description", null, 150), new Microsoft.Data.SqlClient.SqlParameter("@zone_id", System.Data.SqlDbType.Int) { Value = DBNull.Value },
                Text("@action", "Delete", 20));
            return Result("/shop/addresses", code, "deleted");
        }
        return Result("/shop/addresses", -1, "added");
    }

    internal static string OrderCard(Row order)
    {
        int id = order.Number("order_id");
        return $"""
            <article class='order-card'>
                <div><h3><a href='/shop/orders/{id}'>Order {id}</a></h3><p>{Encode(Format(order.GetValueOrDefault("order_date")))}</p></div>
                {Status(order.Text("status"))}
                <strong>{Flow.EGP(Flow.Number(order, "total_amount"))}</strong>
            </article>
            """;
    }

    internal static string Status(string status) =>
        $"<span class='status {(status switch { "Delivered" => "good", "Cancelled" => "bad", _ => "live" })}'>{Encode(status)}</span>";

    internal static string Metric(string label, string value) =>
        $"<div class='metric'><span>{Encode(label)}</span><strong>{Encode(value)}</strong></div>";
}
