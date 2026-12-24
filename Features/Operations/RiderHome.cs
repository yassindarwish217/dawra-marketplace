using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

// The rider's first page, made for one hand on a phone: the shift on top, then one card per delivery with one next step.
internal static class RiderHome
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/rider", Deliveries).RequireAuthorization(policy => policy.RequireRole("Rider"));
        app.MapPost("/rider/availability", Availability).RequireAuthorization(policy => policy.RequireRole("Rider"));
        app.MapPost("/rider/delivery", Delivery).RequireAuthorization(policy => policy.RequireRole("Rider"));
    }

    private static async Task<IResult> Deliveries(HttpContext context, Html html, Database db)
    {
        if (!db.IsConfigured) return Unavailable(context, html);
        var ct = context.RequestAborted;
        int id = UserId(context);
        var profile = (await db.QueryAsync("""
            SELECT p.*, e.completed_deliveries, e.total_earnings, r.avg_rating, r.ratings_count FROM dbo.h_RiderProfile(@id) p
            CROSS APPLY dbo.My_Earnings(@id, CAST(GETDATE() AS date), CAST(GETDATE() AS date)) e CROSS APPLY dbo.My_Rating_Summary(@id) r
            """, ct, Int("@id", id))).SingleOrDefault();
        if (profile is null) return Results.Redirect("/denied");
        // What the customer still owes for this part: its products and delivery, minus its share of a voucher (as in h_CancelSubOrder).
        var jobs = await db.QueryAsync("""
            SELECT j.*, b.image, b.name_ar AS business_name_ar, pay.method, CAST(s.delivery_fee * 0.80 AS decimal(10,2)) AS earns,
                   s.total_price + s.delivery_fee - CASE WHEN o.discount_amount > 0 AND parts.products > 0
                       THEN ROUND(o.discount_amount * s.total_price / parts.products, 2) ELSE 0 END AS amount
            FROM dbo.My_Active_Deliveries(@id) j
            JOIN dbo.SubOrder s ON s.suborder_id = j.suborder_id JOIN dbo.Business b ON b.business_id = s.business_id
            JOIN dbo.Orders o ON o.order_id = s.order_id LEFT JOIN dbo.Payment pay ON pay.order_id = o.order_id
            CROSS APPLY (SELECT SUM(total_price) AS products FROM dbo.SubOrder WHERE order_id = o.order_id) parts
            ORDER BY CASE j.status WHEN 'Picked Up' THEN 0 ELSE 1 END, j.assigned_at, j.delivery_id
            """, ct, Int("@id", id));
        var items = jobs.Count == 0 ? [] : await db.QueryAsync("""
            SELECT j.delivery_id, p.name AS product, p.name_ar AS product_ar, p.image, ci.quantity FROM dbo.My_Active_Deliveries(@id) j
            JOIN dbo.SubOrder s ON s.suborder_id = j.suborder_id JOIN dbo.Orders o ON o.order_id = s.order_id
            JOIN dbo.CartItem ci ON ci.cart_id = o.cart_id JOIN dbo.Product p ON p.product_id = ci.product_id AND p.business_id = s.business_id
            ORDER BY p.name
            """, ct, Int("@id", id));
        bool online = profile.Flag("is_available");
        var content = "<div class='rider'>" + Shift(context, html, profile, online) + "<section class='jobs' aria-labelledby='deliveries'><h2 id='deliveries'>Your deliveries</h2>" +
            Message(context, ("availability", online ? "You’re online." : "You’re offline."), ("delivery", "Delivery status updated.")) +
            string.Concat(jobs.Select(job => Job(context, html, job, items.Where(item => item.Number("delivery_id") == job.Number("delivery_id")))));
        if (jobs.Count == 0)
            content += "<div class='waiting'><img class='photo' src='/images/courier.jpg' width='1200' height='800' alt=''>" + (online
                ? "<strong>Waiting for orders</strong><p>New deliveries appear here by themselves.</p>"
                : "<strong>You’re offline</strong><p>Go online to receive deliveries.</p>") + "</div>";
        return html.Page(context, "Deliveries", content + "</section></div>");
    }

    private static string Shift(HttpContext context, Html html, Row profile, bool online)
    {
        var rating = profile.Number("ratings_count") == 0 ? "—" : $"<span aria-hidden='true'>★</span> {Number(profile, "avg_rating"):0.0}";
        return $"""
            <section class='shift{(online ? " on" : "")}'>
              <div class='shift-who'><h1>{Encode(profile.Text("rider_name"))}</h1><p>{Icon("pin")}<span>{Encode(profile.Text("zone_name"))}</span></p></div>
              <div class='shift-switch'><p class='shift-state'><span aria-hidden='true'></span><strong>{(online ? "Online" : "Offline")}</strong></p>
                {html.Post(context, "/rider/availability", Hidden("available", online ? "0" : "1"), online ? "Go offline" : "Go online", formClass: "shift-toggle")}</div>
              <dl class='shift-numbers'>
                <div class='earned'><dt>Earned today</dt><dd>{EGP(Number(profile, "total_earnings"))}</dd></div>
                <div><dt>Delivered today</dt><dd>{profile.Number("completed_deliveries")}</dd></div>
                <div><dt>Rating</dt><dd>{rating}</dd></div>
              </dl>
            </section>
            """;
    }

    private static string Job(HttpContext context, Html html, Row job, IEnumerable<Row> items)
    {
        bool carrying = job.Text("status") == "Picked Up", cash = job.Text("method") == "Cash";
        var food = string.Concat(items.Select(item => $"<li>{Shop.Plate(item, "plate tiny")}<span><b>{item.Number("quantity")}×</b> <span>{Encode(Name(context, item, "product"))}</span></span></li>"));
        return $"""
            <article class='job{(carrying ? " carrying" : "")}'>
              <div class='job-photo'>{Shop.StorePhoto(job)}<span class='offer'>Order {job.Number("order_id")}</span></div>
              <div class='job-body'>
                <h3>{(carrying ? "Deliver to the customer" : "Pick up from the store")}</h3>
                <ol class='route'>
                  <li class='{(carrying ? "done" : "here")}'><strong>{Encode(Name(context, job, "business_name"))}</strong><span>{Encode(job.Text("zone_name"))}</span></li>
                  <li class='{(carrying ? "here" : "")}'><strong>{Encode(job.Text("customer_name"))}</strong><span>{Encode(job.Text("address_description"))}</span></li>
                </ol>
                <ul class='job-items'>{food}</ul>
                <dl class='job-money'>
                  <div class='{(cash ? "cash" : "")}'><dt>{(cash ? "Collect in cash" : "Payment")}</dt><dd>{(cash ? EGP(Number(job, "amount")) : "Already paid")}</dd></div>
                  <div><dt>You earn</dt><dd>{EGP(Number(job, "earns"))}</dd></div>
                </dl>
                {html.Post(context, "/rider/delivery", Hidden("delivery_id", job.Text("delivery_id")) + Hidden("action", carrying ? "deliver" : "pickup"),
                    carrying ? "Mark delivered" : "Mark picked up", formClass: "job-action")}
              </div>
            </article>
            """;
    }

    private static async Task<IResult> Availability(HttpContext context, Database db)
    {
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var value = form["available"].ToString();
        if (value is not ("0" or "1")) return Done("/rider", -1, "availability");
        return Done("/rider", await db.ExecuteAsync("dbo.Set_Rider_Availability", context.RequestAborted,
            Int("@rider_id", UserId(context)), Flag("@is_available", value == "1")), "availability");
    }

    private static async Task<IResult> Delivery(HttpContext context, Database db)
    {
        var ct = context.RequestAborted;
        var form = await context.Request.ReadFormAsync(ct);
        var action = form["action"].ToString();
        if (action is not ("pickup" or "deliver") || !Positive(form["delivery_id"], out int id)) return Done("/rider", -1, "delivery");
        var owned = await db.QueryAsync("SELECT delivery_id FROM dbo.My_Active_Deliveries(@rider) WHERE delivery_id = @delivery",
            ct, Int("@rider", UserId(context)), Int("@delivery", id));
        if (owned.Count == 0) return Done("/rider", -3, "delivery");
        return Done("/rider", await db.ExecuteAsync(action == "pickup" ? "dbo.Mark_Picked_Up" : "dbo.Mark_Delivered", ct, Int("@delivery_id", id)), "delivery");
    }
}
