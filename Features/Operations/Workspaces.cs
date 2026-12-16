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

    private static string Dashboard(string role, string name, string subtitle, string links) =>
        $"<section class='dashboard'>{Heading(role, name, subtitle)}<div class='actions'>{links}</div></section>";

    private static IResult Setup(HttpContext context, Html html) => html.Page(context, "Connect the database",
        Heading("SQL Server", "Database connection required", "Configure the SQL Server connection, then reopen the workspace."), 503);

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
        var content = Dashboard(profile.Text("role"), "Operations",
            profile.Text("zone_name").Length > 0 ? "Managing " + profile.Text("zone_name") : "Marketplace overview",
            Link("/admin/manage", "Manage marketplace", "button") + Link("/admin/reports", "Platform reports") +
            (profile.Text("role") == "Super Admin" ? Link("/admin/users", "User directory") : "")) +
            Flash(context, new Dictionary<string, string> { ["approved"] = "Business approved.", ["rejected"] = "Business rejected." }) +
            "<section aria-labelledby='health'><h2 id='health'>Platform health today</h2><div class='metric-grid'>" +
            string.Concat(metrics.Select(m => Metric(m.Label, Format(snapshot?.GetValueOrDefault(m.Key))))) + "</div></section>" +
            (discrepancies.Count == 0 ? Notice("All order totals reconcile.", true) : Notice("Some order totals do not match. Review the discrepancies below.") +
                Table("Order discrepancies", discrepancies, ("order_id", "Order"), ("expected_total", "Expected"), ("order_total", "Recorded"), ("payment_amount", "Paid"))) +
            "<section aria-labelledby='approvals'><h2 id='approvals'>Pending business approvals</h2>" +
            (cards.Length == 0 ? "<p class='muted'>There are no businesses waiting for your review.</p>" : $"<div class='role-grid'>{cards}</div>") + "</section>";
        content += Table("Live order queue", queue, ("order_id", "Order"), ("business_name", "Store"),
            ("zone_name", "Zone"), ("status", "Stage"), ("minutes_open", "Minutes since checkout"));
        return html.Page(context, "Admin workspace", content);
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
        var content = Heading("Partner", "My business", "Review your business status and product catalog.");
        if (business is null)
            return html.Page(context, "Partner workspace", content + "<section class='panel'><h2>No business registered</h2><p>Register your business to start selling. An admin reviews it before it goes live.</p>" + Link("/partner/manage", "Register my business", "button") + "</section>");
        var incoming = await db.QueryAsync("""
            SELECT s.order_id, s.suborder_id, p.name AS product, ci.quantity, ci.notes
            FROM dbo.SubOrder s
            JOIN dbo.Orders o ON o.order_id = s.order_id
            JOIN dbo.CartItem ci ON ci.cart_id = o.cart_id
            JOIN dbo.Product p ON p.product_id = ci.product_id AND p.business_id = s.business_id
            WHERE s.business_id = @business AND s.status = 'Placed'
            ORDER BY s.order_id, p.name
            """, ct, Int("@business", business.Number("business_id")));
        var orders = await db.QueryAsync("""
            SELECT o.order_id, o.order_date, s.status, s.total_price, d.delivered_at
            FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id=s.order_id
            LEFT JOIN dbo.Delivery d ON d.suborder_id=s.suborder_id
            WHERE s.business_id=@business ORDER BY o.order_date DESC, o.order_id DESC
            """, ct, Int("@business", business.Number("business_id")));
        var products = await db.QueryAsync("SELECT * FROM dbo.h_MyProducts(@id) ORDER BY stock, product_name", ct, Int("@id", id));
        content = Dashboard("Partner", business.Text("business_name"),
            $"{business.Text("zone_name")} · {business.Text("status")} · {Hours(business["opening_hour"], business["closing_hour"])}",
            Link("/partner/manage#inventory", "Manage inventory", "button") + Link("/partner/reports", "Sales reports")) +
            "<div class='metric-grid'>" +
            Metric("Awaiting acceptance", incoming.Select(r => r.Number("suborder_id")).Distinct().Count().ToString()) +
            Metric("Waiting for a rider", orders.Count(o => o.Text("status") == "Accepted").ToString()) +
            Metric("In delivery", orders.Count(o => o.Text("status") is "Assigned" or "Picked Up").ToString()) +
            Metric("Delivered sales · all time", Flow.EGP(orders.Where(o => o.Text("status") == "Delivered").Sum(o => Flow.Number(o, "total_price")))) +
            Metric("Products at 5 units or less", products.Count(p => p.Number("stock") <= 5).ToString()) + "</div>";
        content += Flow.Message(context, ("accepted", "Order accepted. A rider picks it up as soon as one is free.")) +
            "<section><h2>Incoming orders</h2>";
        if (incoming.Count == 0) content += "<p>No orders waiting for acceptance.</p>";
        foreach (var group in incoming.GroupBy(row => row.Number("suborder_id")))
        {
            var items = string.Concat(group.Select(row =>
                $"<li>{row.Number("quantity")} × {Encode(row.Text("product"))} {Encode(row.Text("notes"))}</li>"));
            content += $"<article class='panel'><h3>Order {group.First().Number("order_id")}</h3><ul>{items}</ul>" +
                html.Post(context, "/partner/accept", Hidden("suborder_id", group.Key), "Accept order") + "</article>";
        }
        content += "</section>";
        if (business.Text("suspension_reason").Length > 0) content += Notice(business.Text("suspension_reason"));
        content += Table("Store orders", orders, ("order_id","Order"), ("order_date","Placed"), ("status","Stage"),
                ("total_price","Products (EGP)"), ("delivered_at","Delivered")) +
            Table("Stock overview", products, ("product_name","Product"), ("category","Category"),
                ("final_price","Selling price (EGP)"), ("stock","Units left"), ("is_available","Enabled"));
        return html.Page(context, "Partner workspace", content);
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
        var content = Dashboard("Rider", profile.Text("rider_name"), profile.Text("zone_name"),
            html.Post(context, "/rider/availability", Hidden("available", available ? "0" : "1"), available ? "Go unavailable" : "Go available") +
            Link("/rider/reports", "History and earnings")) +
            "<div class='metric-grid'>" + Metric("Availability", available ? "Available" : "Offline") +
            Metric("Active deliveries", deliveries.Count.ToString()) + Metric("Delivered today", today.Text("completed_deliveries")) +
            Metric("Earned today", Flow.EGP(Flow.Number(today, "total_earnings"))) + "</div>" +
            Flash(context, new Dictionary<string, string> { ["availability"] = "Availability updated.", ["delivery"] = "Delivery status updated." }) +
            "<section aria-labelledby='deliveries'><h2 id='deliveries'>Active deliveries</h2>";
        if (deliveries.Count == 0) content += "<p class='muted'>You have no active deliveries.</p>";
        else
        {
            content += "<div class='role-grid'>" + string.Concat(deliveries.Select(d =>
            {
                bool pickedUp = d.Text("status") == "Picked Up";
                return $"<article class='panel'><h3>{Encode(d.Text("business_name"))}</h3><p class='muted'>Order {d.Number("order_id")}</p>" +
                    Flow.Tracker(d.Text("status"), null, d.GetValueOrDefault("assigned_at"), null, null) +
                    $"<p class='status'>{(pickedUp ? "Next: deliver to the customer" : "Next: pick up from the business")}</p>" +
                    $"<p>{Encode(d.Text("customer_name"))}<br>{Encode(d.Text("address_description"))}</p>" +
                    html.Post(context, "/rider/delivery", Hidden("delivery_id", d.Text("delivery_id")) + Hidden("action", pickedUp ? "deliver" : "pickup"),
                        pickedUp ? "Mark delivered" : "Mark picked up") + "</article>";
            })) + "</div>";
        }
        return html.Page(context, "Rider workspace", content + "</section>");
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
        var orders = await db.QueryAsync("SELECT TOP 5 * FROM dbo.My_Order_History(@id) ORDER BY order_date DESC, order_id DESC",
            ct, Int("@id", id));
        var vouchers = await db.QueryAsync("SELECT * FROM dbo.h_MyVouchers(@id) ORDER BY expiry_date", ct, Int("@id", id));
        var content = Dashboard("Customer", profile.Text("customer_name"), "Delivering to " +
            (profile.Text("active_zone") is { Length: > 0 } zone ? zone : "your next address"),
            Link("/shop", "Browse stores", "button") + Link("/shop/addresses", "Saved addresses") + Link("/shop/cards", "Saved cards")) +
            "<div class='metric-grid'>" + Metric("Wallet balance", Flow.EGP(Flow.Number(profile,"wallet_balance"))) +
            Metric("Active address", profile.Text("active_address") is { Length: > 0 } label ? label : "Add an address") +
            Metric("Available vouchers", vouchers.Count.ToString()) + "</div><h2>Recent orders</h2><div class='order-list'>";
        foreach (var order in orders)
        {
            int number = order.Number("order_id");
            content += $"<article class='order-card'><strong>Order {number}</strong><span class='status'>{Encode(order.Text("status"))}</span>" +
                $"{Flow.EGP(Flow.Number(order, "total_amount"))}{Link($"/shop/orders/{number}", "View order")}</article>";
        }
        if (orders.Count == 0) content += "<p>Your first order will appear here.</p>";
        content += "</div>" + Link("/shop/orders", "All orders", "text-link") + "<h2>Your vouchers</h2><div class='role-grid'>";
        if (vouchers.Count == 0) content += "<p>No unused vouchers.</p>";
        foreach (var voucher in vouchers)
        {
            var value = voucher.Flag("is_percentage") ? $"{Flow.Number(voucher,"amount"):0.##}%" : Flow.EGP(Flow.Number(voucher,"amount"));
            content += $"<article class='ticket'><small>{Encode(voucher.Text("promo_code"))}</small><h3>{value} off</h3>" +
                $"Use by {Encode(Format(voucher["expiry_date"]))}</article>";
        }
        content += "</div>";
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

    internal static string Metric(string label, string value) =>
        $"<div class='metric'><span>{Encode(label)}</span><strong>{Encode(value)}</strong></div>";
}
