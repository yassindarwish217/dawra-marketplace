using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

// The first page of a store: orders to accept and follow, what is running low, and the latest sales.
internal static class PartnerHome
{
    private const int Latest = 10;

    public static void Map(WebApplication app)
    {
        app.MapGet("/partner", Orders).RequireAuthorization(policy => policy.RequireRole("Partner"));
        app.MapPost("/partner/accept", Accept).RequireAuthorization(policy => policy.RequireRole("Partner"));
        app.MapPost("/partner/reject", Reject).RequireAuthorization(policy => policy.RequireRole("Partner"));
    }

    private static async Task<IResult> Orders(HttpContext context, Html html, Database db)
    {
        if (!db.IsConfigured) return Unavailable(context, html);
        var ct = context.RequestAborted;
        int id = UserId(context);
        var business = (await db.QueryAsync("""
            SELECT b.*, r.avg_rating, r.ratings_count, dbo.h_IsBusinessOpen(b.opening_hour, b.closing_hour, CONVERT(time, GETDATE())) AS is_open,
                   today.orders_today, today.sales_today
            FROM dbo.h_MyBusiness(@id) b LEFT JOIN dbo.BusinessRatingsSummary r ON r.business_id = b.business_id
            CROSS APPLY (SELECT COUNT(*) AS orders_today, ISNULL(SUM(s.total_price), 0) AS sales_today
                         FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id = s.order_id
                         WHERE s.business_id = b.business_id AND s.status <> 'Cancelled' AND CAST(o.order_date AS date) = CAST(GETDATE() AS date)) today
            """, ct, Int("@id", id))).SingleOrDefault();
        if (business is null)
            return html.Page(context, "Orders", "<section class='start'><img class='photo plate large' src='/images/courier.jpg' width='1200' height='800' alt=''><div>" +
                Heading("Open your store on Dawra", "Add your store and its hours. An admin checks it, then customers in your area can order.") +
                Link("/partner/store", "Register my store", "button big") + "</div></section>");

        var store = Int("@business", business.Number("business_id"));
        var active = await db.QueryAsync("""
            SELECT s.order_id, s.suborder_id, s.status, s.total_price, p.product_id, p.name AS product, p.name_ar AS product_ar, p.image, ci.quantity, ci.notes,
                   DATEDIFF(minute, o.order_date, GETDATE()) AS minutes_open, u.first_name + ' ' + u.last_name AS rider_name
            FROM dbo.SubOrder s
            JOIN dbo.Orders o ON o.order_id = s.order_id
            JOIN dbo.CartItem ci ON ci.cart_id = o.cart_id
            JOIN dbo.Product p ON p.product_id = ci.product_id AND p.business_id = s.business_id
            LEFT JOIN dbo.Delivery d ON d.suborder_id = s.suborder_id
            LEFT JOIN dbo.Users u ON u.user_id = d.rider_id
            WHERE s.business_id = @business AND s.status IN ('Placed', 'Accepted', 'Assigned', 'Picked Up')
            ORDER BY o.order_date, s.suborder_id, p.name
            """, ct, store);
        bool all = context.Request.Query["orders"] == "all";
        var finished = await db.QueryAsync("""
            SELECT latest.*, p.name AS product, p.name_ar AS product_ar, p.image, ci.quantity
            FROM (SELECT TOP (@limit) s.order_id, s.status, s.total_price, s.business_id, o.order_date, o.cart_id, COUNT(*) OVER () AS total
                  FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id = s.order_id
                  WHERE s.business_id = @business AND s.status IN ('Delivered', 'Cancelled') ORDER BY o.order_date DESC, o.order_id DESC) latest
            JOIN dbo.CartItem ci ON ci.cart_id = latest.cart_id
            JOIN dbo.Product p ON p.product_id = ci.product_id AND p.business_id = latest.business_id
            ORDER BY latest.order_date DESC, latest.order_id DESC, p.name
            """, ct, store, Int("@limit", all ? int.MaxValue : Latest));
        var low = await db.QueryAsync("""
            SELECT product_id, product_name, product_name_ar, image, stock FROM dbo.h_MyProducts(@id)
            WHERE is_available = 1 AND stock <= 5 ORDER BY stock, product_name
            """, ct, Int("@id", id));

        var content = Head(context, business) +
            Message(context, ("accepted", "Order accepted. A rider picks it up as soon as one is free."), ("rejected", "Order rejected. The customer can see why.")) +
            Notice(business.Text("suspension_reason")) + Board(context, html, active) +
            "<div class='shop-columns'>" + Finished(context, finished, all);
        if (low.Count > 0)
            content += "<section class='low'><h2>Running low</h2><ul>" + string.Concat(low.Select(p =>
                $"<li><a href='/partner/manage/{p.Number("product_id")}'>{Shop.Plate(p, "plate small")}<strong>{Encode(Name(context, p, "product_name"))}</strong>" +
                $"<span class='status {(p.Number("stock") == 0 ? "bad" : "live")}'>{(p.Number("stock") == 0 ? "Sold out" : $"{p.Number("stock")} left")}</span></a></li>")) + "</ul></section>";
        return html.Page(context, "Orders", content + "</div>");
    }

    // The store as its customers know it, with today's numbers.
    private static string Head(HttpContext context, Row business)
    {
        var state = business.Text("status") switch
        {
            "Active" when business.Flag("is_open") => ("good", "Open now"),
            "Active" => ("bad", "Closed"),
            "Pending" => ("live", "Waiting for approval"),
            var other => ("bad", other)
        };
        var rating = business.Number("ratings_count") == 0 ? "—"
            : $"<span class='rating'><b aria-hidden='true'>★</b> {Number(business, "avg_rating"):0.0} <small>({business.Number("ratings_count")})</small></span>";
        return $"""
            <section class='shop-head'>
              <div class='shop-photo'>{Shop.StorePhoto(business, lazy: false)}</div>
              <div class='shop-id'>
                <h1>{Encode(Name(context, business, "business_name"))}</h1>
                <p class='shop-state'><span class='status {state.Item1}'>{Encode(state.Item2)}</span> <span>{Encode(business.Text("zone_name"))}</span> <span>{Encode(Hours(business["opening_hour"], business["closing_hour"]))}</span></p>
                <dl class='store-numbers'>
                  <div><dt>Orders today</dt><dd>{business.Number("orders_today")}</dd></div>
                  <div><dt>Sales today</dt><dd>{EGP(Number(business, "sales_today"))}</dd></div>
                  <div><dt>Rating</dt><dd>{rating}</dd></div>
                </dl>
              </div>
            </section>
            """;
    }

    // The same journey customers follow on their order page: one stop per stage, with its orders under it, oldest first.
    private static string Board(HttpContext context, Html html, List<Row> rows)
    {
        var stages = new (string Status, string Title, string Hint)[]
        {
            ("Placed", "New", "Accept to start preparing."),
            ("Accepted", "Preparing", "Waiting for a free rider."),
            ("Assigned", "Rider coming", "Have it ready at the counter."),
            ("Picked Up", "On the way", "The rider has it."),
        };
        var parts = rows.GroupBy(r => r.Number("suborder_id")).ToList();
        var board = string.Concat(stages.Select(stage =>
        {
            var tickets = parts.Where(part => part.First().Text("status") == stage.Status).Select(part => Ticket(context, html, part)).ToList();
            var key = stage.Status.Replace(' ', '-');
            return $"<section class='stage{(tickets.Count > 0 ? " busy" : "")}' data-stage='{Encode(stage.Status)}' aria-labelledby='stage-{key}'>" +
                $"<header><span class='stop'>{tickets.Count}</span><h3 id='stage-{key}'>{stage.Title}</h3><p>{stage.Hint}</p></header>{string.Concat(tickets)}</section>";
        }));
        return "<section class='kitchen' aria-labelledby='board-title'><h2 id='board-title'>Orders in progress</h2>" + $"<div class='stages'>{board}</div>" +
            (parts.Count == 0 ? "<p class='quiet-kitchen'><strong>No orders right now</strong><span>New orders appear here by themselves.</span></p>" : "") + "</section>";
    }

    private static string Ticket(HttpContext context, Html html, IGrouping<int, Row> part)
    {
        var first = part.First();
        int minutes = first.Number("minutes_open");
        bool isNew = first.Text("status") == "Placed";
        var items = string.Concat(part.Select(item => $"<li>{Shop.Plate(item, "plate tiny")}<span><b>{item.Number("quantity")}×</b> <span>{Encode(Name(context, item, "product"))}</span>" +
            (item.Text("notes").Length > 0 ? $"<small>{Encode(item.Text("notes"))}</small>" : "") + "</span></li>"));
        return $"<article class='kitchen-ticket{(isNew && minutes >= 10 ? " late" : "")}'>" +
            $"<header><h4>Order {first.Number("order_id")}</h4><span class='ticket-time'>{Icon("clock")}<span>{minutes} min</span></span></header><ul>{items}</ul>" +
            (first.Text("rider_name").Length > 0 ? $"<p class='ticket-rider'>{Icon("scooter")}<span>{Encode(first.Text("rider_name"))}</span></p>" : "") +
            $"<p class='ticket-total'><span>Total</span> <strong>{EGP(Number(first, "total_price"))}</strong></p>" +
            (isNew ? html.Post(context, "/partner/accept", Hidden("suborder_id", part.Key), "Accept order") + RejectForm(context, html, part) : "") + "</article>";
    }

    // Rejecting asks for one reason, because the customer reads it. A product that ran out is also taken out of stock.
    private static string RejectForm(HttpContext context, Html html, IGrouping<int, Row> part)
    {
        static string Reason(string value, string text) => $"<label><input type='radio' name='reason' value='{value}' required><span>{text}</span></label>";
        return "<details class='reject'><summary>Reject</summary>" + html.Post(context, "/partner/reject", Hidden("suborder_id", part.Key) +
            "<fieldset class='choices one'><legend>Why can’t you take it?</legend>" +
            string.Concat(part.Select(item => Reason(item.Text("product_id"), $"{Encode(Name(context, item, "product"))} is sold out"))) +
            Reason("Too busy", "We are too busy") + Reason("Closing", "We are closing") + "</fieldset>", "Reject order") + "</details>";
    }

    private static string Finished(HttpContext context, List<Row> rows, bool all)
    {
        var list = string.Concat(rows.GroupBy(r => r.Number("order_id")).Select(order =>
        {
            var first = order.First();
            return $"<li class='sale'><span class='pile'>{string.Concat(order.Take(3).Select(item => Shop.Plate(item, "plate small")))}</span>" +
                $"<span class='sale-text'><strong>Order {order.Key}</strong><span>{string.Join(' ', order.Select(item => $"<span>{item.Number("quantity")} × {Encode(Name(context, item, "product"))}</span>"))}</span>" +
                $"<small>{Encode(Format(first["order_date"]))}</small></span>{Workspaces.Status(first.Text("status"))}<strong class='sum-end'>{EGP(Number(first, "total_price"))}</strong></li>";
        }));
        return "<section class='sales'><h2>Finished orders</h2>" + (list.Length == 0 ? "<p class='muted'>Orders you complete are listed here.</p>" : $"<ul>{list}</ul>") +
            (!all && rows.Count > 0 && rows[0].Number("total") > Latest ? Link("/partner?orders=all", "Show all orders", "text-link") : "") + "</section>";
    }

    private static async Task<IResult> Accept(HttpContext context, Database db)
    {
        var ct = context.RequestAborted;
        var form = await context.Request.ReadFormAsync(ct);
        if (!Positive(form["suborder_id"], out int id)) return Done("/partner", -1, "accepted");
        return Done("/partner", await db.ExecuteAsync("dbo.Accept_SubOrder", ct,
            Int("@suborder_id", id), Int("@partner_id", UserId(context))), "accepted");
    }

    private static async Task<IResult> Reject(HttpContext context, Database db)
    {
        var ct = context.RequestAborted;
        var form = await context.Request.ReadFormAsync(ct);
        // The reason is the number of the product that ran out, or one of the fixed texts, which the procedure checks.
        bool soldOut = Positive(form["reason"], out int product);
        if (!Positive(form["suborder_id"], out int id)) return Done("/partner", -1, "rejected", "order-rejected");
        return Done("/partner", await db.ExecuteAsync("dbo.Reject_SubOrder", ct, Int("@suborder_id", id), Int("@partner_id", UserId(context)),
            Text("@reason", soldOut ? "Sold out" : form["reason"].ToString(), 20), Id("@product_id", soldOut ? product : null)), "rejected", "order-rejected");
    }
}
