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
        app.MapGet("/partner", Partner).RequireAuthorization(policy => policy.RequireRole("Partner"));
        app.MapPost("/partner/accept", Accept).RequireAuthorization(policy => policy.RequireRole("Partner"));
        app.MapGet("/rider", Rider).RequireAuthorization(policy => policy.RequireRole("Rider"));
        app.MapPost("/rider/availability", Availability).RequireAuthorization(policy => policy.RequireRole("Rider"));
        app.MapPost("/rider/delivery", Delivery).RequireAuthorization(policy => policy.RequireRole("Rider"));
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

    private static async Task<IResult> Partner(HttpContext context, Html html, Database db)
    {
        if (!db.IsConfigured) return Setup(context, html);
        var ct = context.RequestAborted;
        int id = UserId(context);
        var business = (await db.QueryAsync("SELECT * FROM dbo.h_MyBusiness(@id)", ct, Int("@id", id))).SingleOrDefault();
        var content = Heading("My business", "Review your business status and product catalog.");
        if (business is null)
            return html.Page(context, "Partner workspace", content + "<section class='panel'><h2>No business registered</h2><p>Register your business to start selling. An admin reviews it before it goes live.</p>" + Link("/partner/manage", "Register my business", "button") + "</section>");
        var incoming = await db.QueryAsync("""
            SELECT s.order_id, s.suborder_id, s.status, p.name AS product, ci.quantity, ci.notes,
                   DATEDIFF(minute, o.order_date, GETDATE()) AS minutes_open, u.first_name + ' ' + u.last_name AS rider_name
            FROM dbo.SubOrder s
            JOIN dbo.Orders o ON o.order_id = s.order_id
            JOIN dbo.CartItem ci ON ci.cart_id = o.cart_id
            JOIN dbo.Product p ON p.product_id = ci.product_id AND p.business_id = s.business_id
            LEFT JOIN dbo.Delivery d ON d.suborder_id = s.suborder_id
            LEFT JOIN dbo.Users u ON u.user_id = d.rider_id
            WHERE s.business_id = @business AND s.status IN ('Placed', 'Accepted', 'Assigned', 'Picked Up')
            ORDER BY o.order_date, s.suborder_id, p.name
            """, ct, Int("@business", business.Number("business_id")));
        var orders = await db.QueryAsync("""
            SELECT o.order_id, o.order_date, s.status, s.total_price, d.delivered_at
            FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id=s.order_id
            LEFT JOIN dbo.Delivery d ON d.suborder_id=s.suborder_id
            WHERE s.business_id=@business ORDER BY o.order_date DESC, o.order_id DESC
            """, ct, Int("@business", business.Number("business_id")));
        var products = await db.QueryAsync("SELECT * FROM dbo.h_MyProducts(@id) ORDER BY stock, product_name", ct, Int("@id", id));
        content = Dashboard(business.Text("business_name"),
            $"{business.Text("zone_name")} · {business.Text("status")} · {Hours(business["opening_hour"], business["closing_hour"])}",
            Link("/partner/manage#inventory", "Manage inventory", "button") + Link("/partner/reports", "Sales reports")) +
            "<div class='metric-grid'>" +
            Metric("Awaiting acceptance", incoming.Where(r => r.Text("status") == "Placed").Select(r => r.Number("suborder_id")).Distinct().Count().ToString()) +
            Metric("Waiting for a rider", orders.Count(o => o.Text("status") == "Accepted").ToString()) +
            Metric("In delivery", orders.Count(o => o.Text("status") is "Assigned" or "Picked Up").ToString()) +
            Metric("Delivered sales · all time", Flow.EGP(orders.Where(o => o.Text("status") == "Delivered").Sum(o => Flow.Number(o, "total_price")))) +
            Metric("Products at 5 units or less", products.Count(p => p.Number("stock") <= 5).ToString()) + "</div>";
        content += Flow.Message(context, ("accepted", "Order accepted. A rider picks it up as soon as one is free.")) +
            Board(context, html, incoming);
        if (business.Text("suspension_reason").Length > 0) content += Notice(business.Text("suspension_reason"));
        content += Table("Store orders", orders, ("order_id","Order"), ("order_date","Placed"), ("status","Stage"),
                ("total_price","Products (EGP)"), ("delivered_at","Delivered")) +
            Table("Stock overview", products, ("product_name","Product"), ("category","Category"),
                ("final_price","Selling price (EGP)"), ("stock","Units left"), ("is_available","Enabled"));
        return html.Page(context, "Partner workspace", content);
    }

    // The kitchen board: one column per stage, one ticket per order part, oldest first.
    private static string Board(HttpContext context, Html html, List<Row> rows)
    {
        var columns = new (string Status, string Title, string Hint)[]
        {
            ("Placed", "New", "Accept to start preparing."),
            ("Accepted", "Preparing", "Waiting for a free rider."),
            ("Assigned", "Rider coming", "Have it ready at the counter."),
            ("Picked Up", "On the way", "The rider has it."),
        };
        var parts = rows.GroupBy(r => r.Number("suborder_id")).ToList();
        var board = string.Concat(columns.Select(column =>
        {
            var tickets = parts.Where(g => g.First().Text("status") == column.Status).Select(g =>
            {
                var first = g.First();
                int minutes = first.Number("minutes_open");
                var late = column.Status == "Placed" && minutes >= 10 ? " late" : "";
                var items = string.Concat(g.Select(r => $"<li><b>{r.Number("quantity")}×</b> {Encode(r.Text("product"))}" +
                    (r.Text("notes").Length > 0 ? $"<small>{Encode(r.Text("notes"))}</small>" : "") + "</li>"));
                var rider = first.Text("rider_name").Length > 0 ? $"<p class='ticket-rider'>{Encode(first.Text("rider_name"))}</p>" : "";
                var action = column.Status == "Placed" ? html.Post(context, "/partner/accept", Hidden("suborder_id", g.Key), "Accept order") : "";
                return $"<article class='kitchen-ticket{late}'><header><h4>Order {first.Number("order_id")}</h4>" +
                    $"<span class='ticket-time'>{minutes} min</span></header><ul>{items}</ul>{rider}{action}</article>";
            }).ToList();
            return $"<section class='board-column' data-stage='{Encode(column.Status)}' aria-labelledby='stage-{column.Status.Replace(' ', '-')}'>" +
                $"<header><h3 id='stage-{column.Status.Replace(' ', '-')}'>{column.Title}</h3><span class='count'>{tickets.Count}</span></header>" +
                $"<p class='muted'>{column.Hint}</p>" +
                (tickets.Count == 0 ? "<p class='board-empty'>Nothing here.</p>" : string.Concat(tickets)) + "</section>";
        }));
        return "<section aria-labelledby='board-title'><h2 id='board-title'>Kitchen board</h2>" +
            $"<div class='kitchen-board'>{board}</div></section>";
    }

    private static async Task<IResult> Accept(HttpContext context, Database db)
    {
        var ct = context.RequestAborted;
        var form = await context.Request.ReadFormAsync(ct);
        if (!int.TryParse(form["suborder_id"], out int id) || id <= 0)
            return Result("/partner", -1, "accepted");
        int code = await db.ExecuteAsync("dbo.Accept_SubOrder", ct,
            Int("@suborder_id", id), Int("@partner_id", UserId(context)));
        return Result("/partner", code, "accepted");
    }

    private static async Task<IResult> Rider(HttpContext context, Html html, Database db)
    {
        if (!db.IsConfigured) return Setup(context, html);
        var ct = context.RequestAborted;
        var profile = (await db.QueryAsync("SELECT * FROM dbo.h_RiderProfile(@id)", ct, Int("@id", UserId(context)))).SingleOrDefault();
        if (profile is null) return Results.Redirect("/denied");
        var deliveries = await db.QueryAsync("SELECT * FROM dbo.My_Active_Deliveries(@id) ORDER BY assigned_at, delivery_id", ct, Int("@id", UserId(context)));
        bool available = profile.Flag("is_available");
        var today = (await db.QueryAsync("SELECT * FROM dbo.My_Earnings(@id, CAST(GETDATE() AS date), CAST(GETDATE() AS date))",
            ct, Int("@id", UserId(context)))).Single();
        var toggle = html.Post(context, "/rider/availability", Hidden("available", available ? "0" : "1"),
            available ? "Go unavailable" : "Go available", formClass: "shift-toggle" + (available ? " on" : ""));
        var content = "<div class='rider-screen'>" +
            $"<section class='rider-top'><div><h1>{Encode(profile.Text("rider_name"))}</h1>" +
            $"<p class='shift-state{(available ? " on" : "")}'><span aria-hidden='true'></span>{(available ? "Available" : "Offline")}</p><p class='rider-zone'>{Encode(profile.Text("zone_name"))}</p></div>{toggle}</section>" +
            "<div class='rider-stats'>" + Metric("Delivered today", today.Text("completed_deliveries")) +
            Metric("Earned today", Flow.EGP(Flow.Number(today, "total_earnings"))) + Metric("Active deliveries", deliveries.Count.ToString()) + "</div>" +
            Flash(context, new Dictionary<string, string> { ["availability"] = "Availability updated.", ["delivery"] = "Delivery status updated." }) +
            "<section aria-labelledby='deliveries'><h2 id='deliveries'>Active deliveries</h2>";
        if (deliveries.Count == 0)
            content += $"<p class='rider-empty'>{(available ? "You're online. New deliveries appear here by themselves." : "Go available to receive deliveries.")}</p>";
        foreach (var d in deliveries)
        {
            bool pickedUp = d.Text("status") == "Picked Up";
            content += $"<article class='job{(pickedUp ? " carrying" : "")}'>" +
                $"<p class='job-step'>{(pickedUp ? "Next: deliver to the customer" : "Next: pick up from the business")}</p>" +
                "<ol class='route'>" +
                $"<li class='{(pickedUp ? "done" : "here")}'><small>Store</small><strong>{Encode(d.Text("business_name"))}</strong><span>Order {d.Number("order_id")}</span></li>" +
                $"<li class='{(pickedUp ? "here" : "")}'><small>Customer</small><strong>{Encode(d.Text("customer_name"))}</strong><span>{Encode(d.Text("address_description"))}</span></li>" +
                "</ol>" +
                html.Post(context, "/rider/delivery", Hidden("delivery_id", d.Text("delivery_id")) + Hidden("action", pickedUp ? "deliver" : "pickup"),
                    pickedUp ? "Mark delivered" : "Mark picked up", formClass: "job-action") + "</article>";
        }
        content += "</section>" + Link("/rider/reports", "History and earnings", "text-link") + "</div>";
        return html.Page(context, "Rider workspace", content);
    }

    private static async Task<IResult> Availability(HttpContext context, Database db)
    {
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var value = form["available"].ToString();
        if (value is not ("0" or "1")) return Result("/rider", -1, "availability");
        var code = await db.ExecuteAsync("dbo.Set_Rider_Availability", context.RequestAborted, Int("@rider_id", UserId(context)), Flag("@is_available", value == "1"));
        return Result("/rider", code, "availability");
    }

    private static async Task<IResult> Delivery(HttpContext context, Database db)
    {
        var ct = context.RequestAborted;
        var form = await context.Request.ReadFormAsync(ct);
        var action = form["action"].ToString();
        if (action is not ("pickup" or "deliver") || !int.TryParse(form["delivery_id"], out int id) || id <= 0)
            return Result("/rider", -1, "delivery");
        var owned = await db.QueryAsync("SELECT delivery_id FROM dbo.My_Active_Deliveries(@rider) WHERE delivery_id = @delivery",
            ct, Int("@rider", UserId(context)), Int("@delivery", id));
        if (owned.Count == 0) return Result("/rider", -3, "delivery");
        var code = await db.ExecuteAsync(action == "pickup" ? "dbo.Mark_Picked_Up" : "dbo.Mark_Delivered", ct, Int("@delivery_id", id));
        return Result("/rider", code, "delivery");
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
