using System.Globalization;
using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

internal static class CustomerOrders
{
    public static void Map(RouteGroupBuilder routes)
    {
        routes.MapGet("/orders", History);
        routes.MapGet("/orders/{id:int}", Detail);
        routes.MapPost("/orders/{id:int}", Act).RequireRateLimiting("orders");
        routes.MapGet("/addresses", Addresses);
        routes.MapPost("/addresses", EditAddress);
    }

    private static Task<List<Row>> Orders(HttpContext ctx, Database db) => db.QueryAsync(
        "SELECT * FROM dbo.My_Order_History(@customer) ORDER BY order_date DESC, order_id DESC", ctx.RequestAborted, Int("@customer", UserId(ctx)));

    private static async Task<IResult> History(HttpContext ctx, Html html, Database db, string? filter)
    {
        var orders = await Orders(ctx, db);
        filter = filter is "active" or "past" ? filter : "all";
        bool IsPast(Row order) => order.Text("status") is "Delivered" or "Cancelled";
        var filtered = filter switch
        {
            "active" => orders.Where(order => !IsPast(order)),
            "past" => orders.Where(IsPast),
            _ => orders
        };
        string Tab(string key, string label, int count) =>
            $"<a href='/shop/orders{(key == "all" ? "" : $"?filter={key}")}'{(filter == key ? " aria-current='page'" : "")}>{label} <span>{count}</span></a>";

        int past = orders.Count(IsPast);
        var content = Heading("My orders", "Track active deliveries and revisit past orders.") + Message(ctx, ("placed", "Order placed.")) +
            $"<nav class='order-tabs' aria-label='Order history filters'>{Tab("all", "All orders", orders.Count)}{Tab("active", "Active", orders.Count - past)}{Tab("past", "Past", past)}</nav>";
        var cards = string.Concat(filtered.Select(Workspaces.OrderCard));
        if (cards.Length == 0)
        {
            var title = filter switch { "active" => "No active orders", "past" => "No past orders", _ => "No orders yet" };
            return html.Page(ctx, "My orders", content + Panel(title, Link("/shop", "Browse stores", "button")));
        }

        return html.Page(ctx, "My orders", content + $"<div class='order-list'>{cards}</div>");
    }

    private static Task<List<Row>> Parts(HttpContext ctx, Database db, int id) => db.QueryAsync(
        "SELECT * FROM dbo.h_OrderSubOrders(@id) ORDER BY suborder_id", ctx.RequestAborted, Int("@id", id));

    private static async Task<IResult> Detail(HttpContext ctx, Html html, Database db, int id)
    {
        var order = (await Orders(ctx, db)).SingleOrDefault(row => row.Number("order_id") == id);
        if (order is null) return Results.NotFound();
        var ct = ctx.RequestAborted;
        var parts = await Parts(ctx, db, id);
        var performance = (await db.QueryAsync("SELECT * FROM dbo.ZoneDeliveryPerformance WHERE zone_name=@zone", ct,
            Text("@zone", order.Text("zone_name"), 50))).SingleOrDefault();
        var zoneMinutes = Convert.ToDouble(performance?.GetValueOrDefault("avg_tracking_time") ?? 0d, CultureInfo.InvariantCulture);
        // Order times are written with SQL Server's GETDATE(), so "now" must come from the same clock (the web server may be in another time zone).
        var now = (DateTime)(await db.QueryAsync("SELECT GETDATE() AS now", ct)).Single()["now"]!;
        var content = Link("/shop/orders", "← All orders", "back") + $"<div class='order-title'>{Heading($"Order {id}", Format(order["order_date"]))}{Workspaces.Status(order.Text("status"))}</div>" +
            Message(ctx, ("cancelled", "Order cancelled."), ("feedback", "Feedback submitted. Thank you."), ("rated", "Rider rating submitted. Thank you.")) +
            "<div class='checkout'><div>";
        // Cash is paid at the door, so a cancelled part lowers what is still to pay. Other payments go back to the wallet.
        bool cash = order.Text("payment_method") == "Cash";
        decimal back = Number(order, "refunded_amount");
        var summary = "<h2>Order summary</h2>" +
                $"<div class='sum'><span>Products</span> <span>{EGP(parts.Sum(p => Number(p, "total_price")))}</span></div>" +
                $"<div class='sum'><span>Delivery</span> <span>{EGP(parts.Sum(p => Number(p, "delivery_fee")))}</span></div>" +
                (Number(order, "discount_amount") > 0 ? $"<div class='sum saving'><span>Voucher</span> <span>−{EGP(Number(order, "discount_amount"))}</span></div>" : "") +
                $"<div class='sum total'><span>Total · {Encode(order.Text("payment_method"))}</span> <strong>{EGP(Number(order, "total_amount"))}</strong></div>" +
                (back > 0 ? $"<div class='sum saving'><span>{(cash ? "Cancelled, nothing to pay" : "Refunded to your wallet")}</span> <span>{(cash ? "−" : "")}{EGP(back)}</span></div>" : "") +
                (back > 0 && cash && order.Text("status") != "Cancelled" ? $"<div class='sum total'><span>{(order.Text("status") == "Delivered" ? "Paid in cash" : "To pay in cash")}</span> <strong>{EGP(Number(order, "total_amount") - back)}</strong></div>" : "") +
                (order.Text("status") == "Cancelled" && Number(order, "discount_amount") > 0 ? "<p class='muted'>The voucher you used is back in your account, unless it has expired since.</p>" : "");
        foreach (var part in parts)
        {
            string status = part.Text("status");
            // A cancelled part has no journey left to show, only its status.
            string body = (status == "Cancelled" ? "" : Tracker(status, order.GetValueOrDefault("order_date"), part.GetValueOrDefault("assigned_at"), part.GetValueOrDefault("picked_up_at"), part.GetValueOrDefault("delivered_at"))) +
                Estimate(status, order, part, zoneMinutes, now) +
                (status == "Placed" ? "<p>Awaiting store acceptance</p>" :
                 status == "Accepted" ? "<p>The store is preparing your order. Finding a rider</p>" :
                 status == "Cancelled" ? CancelReason(ctx, part) : $"<p>Rider {Encode(Format(part.GetValueOrDefault("rider_name")))}</p>") +
                $"<p class='muted'>Products {EGP(Number(part, "total_price"))} · Delivery {EGP(Number(part, "delivery_fee"))}</p>";
            if (status == "Delivered")
            {
                string suborder = Hidden("suborder_id", part.Number("suborder_id"));
                if (!part.Flag("has_feedback")) body += html.Post(ctx, $"/shop/orders/{id}", Hidden("action", "feedback") + suborder +
                    Input("Headline", "headline", 100) + Input("Feedback", "description", 500, required: false) + Pick("Business rating", "rating", "1", "2", "3", "4", "5"), "Leave feedback");
                if (part.GetValueOrDefault("delivery_id") is not null && part.GetValueOrDefault("rider_rating") is null)
                    body += html.Post(ctx, $"/shop/orders/{id}", Hidden("action", "rate") + suborder + Pick("Rider rating", "rating", "1", "2", "3", "4", "5"), "Rate rider");
            }
            content += $"<section class='panel part'><div class='part-title'>{Shop.Plate(part, "plate small")}<h2>{Encode(Name(ctx, part, "business_name"))}</h2>{Workspaces.Status(status)}</div>{body}</section>";
        }
        content += $"</div><aside><section class='panel'>{summary}</section>";
        if (order.Text("status") is not ("Cancelled" or "Delivered") && parts.Count > 0 && parts.All(p => p.Text("status") is not ("Picked Up" or "Delivered")))
        {
            // Cancel_Order refunds everything that was paid and not yet refunded (h_CancelOrder); the payment amount equals the order total.
            var refund = EGP(Math.Max(Number(order, "total_amount") - back, 0));
            const string destination = "It will be added to your wallet balance.";
            content += Panel("Cancel order", (cash ? "<p>You pay in cash at the door, so cancelling costs nothing.</p>" : $"<p>If you cancel, you get back <strong>{refund}</strong>. {destination}</p>") +
                html.Post(ctx, $"/shop/orders/{id}", Hidden("action", "cancel"), "Cancel order",
                    $"Cancel order {id}? This cannot be undone." + (cash ? "" : $" {refund} will be refunded. {destination}")));
        }
        var addresses = await db.QueryAsync("SELECT * FROM dbo.h_MyAddresses(@id) WHERE zone_name=@zone ORDER BY description", ct,
            Int("@id", UserId(ctx)), Text("@zone", order.Text("zone_name"), 50));
        if (addresses.Count > 0) content += Panel("Reorder", html.Post(ctx, $"/shop/orders/{id}", Hidden("action", "reorder") +
            Select("Delivery address", "address_id", Options(addresses, "address_id", "description")), "Copy to cart",
            "Copy available items into a new cart and make the selected address active?"));
        return html.Page(ctx, $"Order {id}", content + "</aside></div>");
    }

    // What the store said when it rejected this part. Other cancellations have no reason to show.
    private static string CancelReason(HttpContext ctx, Row part) => part.Text("cancel_reason") switch
    {
        "Sold out" => $"{Encode(Name(ctx, part, "cancel_product"))} is sold out.",
        "Too busy" => "The store is too busy right now.",
        "Closing" => "The store is closing.",
        "No answer" => "The store did not answer in time.",
        _ => ""
    } is { Length: > 0 } reason ? $"<p class='cancel-reason'><strong>The store could not take this order</strong> <span>{reason}</span></p>" : "";

    // Predicts when a part of an order arrives from data the database already has:
    // the business's promised delivery time and the zone's real pickup-to-door average (ZoneDeliveryPerformance).
    // A zone average far above the promise (for example one very late delivery) is ignored so one outlier cannot push the estimate days ahead.
    private static string Estimate(string status, Row order, Row part, double zoneMinutes, DateTime now)
    {
        if (status is not ("Placed" or "Accepted" or "Assigned" or "Picked Up")) return "";
        int promise = Math.Max(1, part.Number("expected_delivery_time"));
        bool zoneUsable = zoneMinutes > 0 && zoneMinutes <= promise * 3;
        DateTime arrival;
        string basis;
        if (status == "Picked Up" && part.GetValueOrDefault("picked_up_at") is DateTime pickup)
        {
            double ride = zoneUsable ? zoneMinutes : promise;
            arrival = pickup.AddMinutes(ride);
            basis = zoneUsable ? $"Picked up at {pickup:HH:mm}; deliveries in this zone take {zoneMinutes:0} min on average from pickup." :
                $"Picked up at {pickup:HH:mm}; based on the business's {promise}-minute delivery time.";
        }
        else if (order.GetValueOrDefault("order_date") is DateTime placed)
        {
            double minutes = zoneUsable ? Math.Max(promise, zoneMinutes) : promise;
            arrival = placed.AddMinutes(minutes);
            basis = zoneUsable ? $"The business promises {promise} min and this zone's real average is {zoneMinutes:0} min, so we use the longer one." :
                $"Based on the business's {promise}-minute delivery time.";
        }
        else return "";
        var left = (int)Math.Round((arrival - now).TotalMinutes);
        string when = left > 0 ? $"In about {left} min" : "Running late, it should arrive any minute";
        return $"<p class='eta{(left > 0 ? "" : " late")}'><strong>Estimated arrival {arrival.ToString("dd MMM, HH:mm", CultureInfo.InvariantCulture)}</strong> <span>{Encode(when)}</span><small>{Encode(basis)}</small></p>";
    }

    private static async Task<IResult> Act(HttpContext ctx, Database db, int id)
    {
        if (!(await Orders(ctx, db)).Any(order => order.Number("order_id") == id)) return Results.NotFound();
        string path = $"/shop/orders/{id}";
        var ct = ctx.RequestAborted;
        var form = await ctx.Request.ReadFormAsync(ct);
        string action = form.Field("action");
        if (action == "cancel") return Done(path, await db.ExecuteAsync("dbo.Cancel_Order", ct, Int("@order_id", id)), "cancelled");
        if (action == "reorder")
        {
            if (!Positive(form.Field("address_id"), out int address)) return Done(path, -1, "reorder");
            var code = await db.ExecuteAsync("dbo.Reorder", ct, Int("@order_id", id), Int("@address_id", address));
            return code == 0 ? Done("/shop/cart", 0, "reordered") : Done(path, code, "reorder");
        }
        if (action is not ("feedback" or "rate") || !Positive(form.Field("suborder_id"), out int part) ||
            !Positive(form.Field("rating"), out int rating) || rating > 5) return Done(path, -1, action == "rate" ? "rated" : "feedback");
        if (!(await Parts(ctx, db, id)).Any(row => row.Number("suborder_id") == part)) return Results.NotFound();
        if (action == "rate") return Done(path, await db.ExecuteAsync("dbo.Rate_Rider", ct, Int("@suborder_id", part), Int("@rider_rating", rating)), "rated");
        if (!form.Size("headline", 100) || !form.Size("description", 500, true)) return Done(path, -1, "feedback");
        return Done(path, await db.ExecuteAsync("dbo.Submit_Feedback", ct, Int("@suborder_id", part),
            Text("@headline", form.Field("headline"), 100), Text("@description", form.Field("description"), 500), Int("@rating", rating)), "feedback");
    }

    private static async Task<IResult> Addresses(HttpContext ctx, Html html, Database db)
    {
        var ct = ctx.RequestAborted;
        var addresses = await db.QueryAsync("SELECT * FROM dbo.h_MyAddresses(@id) ORDER BY description", ct, Int("@id", UserId(ctx)));
        var zones = await db.QueryAsync("SELECT * FROM dbo.h_ZoneList ORDER BY zone_name", ct);
        string content = Heading("Saved addresses", "Choose where your next order goes.") +
            Message(ctx, ("saved", "Address updated."), ("added", "Address added and made active."),
                ("deleted", "Address deleted."), ("active", "Active address changed."));
        if (addresses.Count == 0) content += "<p>Add your first address to see stores in your area.</p>";
        content += "<div class='places'>";
        foreach (var address in addresses.OrderByDescending(a => a.Flag("is_active")))
        {
            var id = Hidden("address_id", address.Number("address_id"));
            var active = address.Flag("is_active") ? "<span class='status'>Delivering here</span>" :
                html.Post(ctx, "/customer/address", Hidden("action", "activate") + id, "Make active");
            content += Panel(address.Text("description"), $"<p>{Encode(address.Text("zone_name"))}</p>" +
                $"<div class='actions'>{active}" +
                html.Post(ctx, "/customer/address", Hidden("action", "delete") + id, "Delete", "Delete this address?") +
                "</div><details><summary>Edit address</summary>" + html.Post(ctx, "/shop/addresses", id +
                    Input("Description", "description", 150, extra: Value(address.Text("description"))) +
                    Select("Zone", "zone_id", Options(zones, "zone_id", "zone_name"), address.Text("zone_id")), "Save changes") +
                "</details>");
        }
        content += "</div>" + Panel("Add an address", html.Post(ctx, "/customer/address", Hidden("action", "add") +
            Input("New address", "description", 150) + Select("Zone", "zone_id", Options(zones, "zone_id", "zone_name")), "Add address"));
        return html.Page(ctx, "Saved addresses", content);
    }

    private static async Task<IResult> EditAddress(HttpContext ctx, Database db)
    {
        var ct = ctx.RequestAborted;
        var form = await ctx.Request.ReadFormAsync(ct);
        if (!Positive(form.Field("address_id"), out int address) || !Positive(form.Field("zone_id"), out int zone) || !form.Size("description", 150))
            return Done("/shop/addresses", -1, "saved", "address-saved");
        return Done("/shop/addresses", await db.ExecuteAsync("dbo.Update_Delete_Customer_Address", ct, Int("@customer_id", UserId(ctx)), Int("@address_id", address),
            Text("@description", form.Field("description"), 150), Int("@zone_id", zone), Text("@action", "Update", 20)), "saved", "address-saved");
    }
}
