using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

public static partial class Shop
{
    public static void Map(WebApplication app)
    {
        var routes = app.MapGroup("/shop").RequireAuthorization(p => p.RequireRole("Customer"));
        routes.AddEndpointFilter(async (call, next) =>
        {
            var context = call.HttpContext;
            var database = context.RequestServices.GetRequiredService<Database>();
            if (!database.IsConfigured) return Unavailable(context, context.RequestServices.GetRequiredService<Html>());
            var profile = (await database.QueryAsync("SELECT * FROM dbo.h_CustomerProfile(@id)", context.RequestAborted,
                Int("@id", UserId(context)))).SingleOrDefault();
            if (profile?.Text("account_status") != "Active") return Results.Redirect("/denied");
            context.Items["ShopProfile"] = profile;
            return await next(call);
        });
        routes.MapGet("/", Browse);
        routes.MapGet("/business/{id:int}", Business);
        routes.MapGet("/product/{id:int}", Product);
        routes.MapGet("/cart", Cart);
        routes.MapPost("/cart", MutateCart);
        routes.MapGet("/cards", Cards);
        routes.MapPost("/cards", AddCard);
        routes.MapPost("/checkout/review", Review);
        routes.MapPost("/checkout/place", Place).RequireRateLimiting("orders");
        routes.MapGet("/favorites", Favorites);
        routes.MapPost("/favorites", ToggleFavorite);
        CustomerOrders.Map(routes);
    }

    internal static Row Profile(HttpContext context) => (Row)context.Items["ShopProfile"]!;

    private static async Task<IResult> Browse(HttpContext ctx, Html html, Database db, string? keyword, string? category,
        string? area, string? sort, string? open, string? deals)
    {
        Row profile = Profile(ctx);
        var zone = profile.Text("active_zone");
        var address = profile.Text("active_address");
        string content = "<div class='page-heading catalog-heading'><h1>What’s nearby?</h1></div>";
        if (profile.Number("active_zone_id") == 0)
            return html.Page(ctx, "Browse", content + Panel("Set a delivery address",
                "<p>Choose an address to see which businesses can deliver to you.</p>" + Link("/shop/addresses", "Manage addresses", "button")));

        var term = keyword?.Trim();
        var selection = category?.Trim();
        if (term?.Length > 100 || selection?.Length > 50)
            return html.Page(ctx, "Browse", content + Notice("Try a shorter name or choose a product category.") + Link("/shop", "Back to browse"), 400);

        bool allAreas = area == "all" || (area != "local" && !string.IsNullOrEmpty(selection) && string.IsNullOrEmpty(term));
        bool openOnly = open == "1";
        sort = sort is "rated" or "fast" ? sort : "name";
        var ct = ctx.RequestAborted;
        var categories = await db.QueryAsync("SELECT category FROM dbo.h_ProductCategories ORDER BY category", ct);
        var options = new[] { ("", "All categories") }.Concat(Options(categories, "category", "category"));
        content += $"""
            <div class='delivery-location'>
                <div><span>Delivering to</span><strong>{Encode(zone)}</strong><span>{Encode(address)}</span></div>
                {Link("/shop/addresses", "Change address", "button secondary")}
            </div>
            <form class='catalog-filters' method='get' action='/shop'>
                {Input("Search stores and products", "keyword", 100, "search", false, Value(term) + " placeholder='Try pizza or Nile Kitchen'")}
                {BrowseSelect("Product category", "category", options, selection ?? "")}
                <details class='filter-more'{(allAreas || openOnly || deals == "1" || sort != "name" ? " open" : "")}>
                    <summary>Area, availability &amp; sorting</summary>
                    <div class='filter-options'>
                        {BrowseSelect("Delivery area", "area", [("local", "My area"), ("all", "All areas")], allAreas ? "all" : "local")}
                        {BrowseSelect("Sort by", "sort", [("name", "Name"), ("rated", "Top rated"), ("fast", "Shortest delivery estimate")], sort)}
                        <label class='filter-check'><input type='checkbox' name='open' value='1'{(openOnly ? " checked" : "")}> Open now</label>
                        <label class='filter-check'><input type='checkbox' name='deals' value='1'{(deals == "1" ? " checked" : "")}> Offers only</label>
                    </div>
                </details>
                <div class='actions'><button type='submit'>Apply filters</button>{Link("/shop", "Reset", "text-link")}</div>
            </form>
            """;

        var matches = await db.QueryAsync("""
            SELECT b.business_id, b.business_name, b.business_type, b.zone_name,
                   business.expected_delivery_time, ratings.avg_rating, ratings.ratings_count, availability.is_open,
                   (SELECT MAX(p.discount_amount) FROM dbo.Product p
                    WHERE p.business_id = b.business_id AND p.is_available = 1 AND p.stock > 0) AS saving
            FROM dbo.allBusinessProfiles b
            JOIN dbo.Business business ON business.business_id = b.business_id
            LEFT JOIN dbo.BusinessRatingsSummary ratings ON ratings.business_id = b.business_id
            CROSS APPLY (SELECT dbo.h_IsBusinessOpen(b.opening_hour, b.closing_hour, CONVERT(time, GETDATE())) AS is_open) availability
            WHERE b.status = 'Active'
              AND (@all_areas = 1 OR b.zone_name = @zone)
              AND (@open_only = 0 OR availability.is_open = 1)
              AND EXISTS (
                  SELECT 1 FROM dbo.Product p WHERE p.business_id = b.business_id
                    AND p.is_available = 1 AND p.stock > 0 AND (@category IS NULL OR p.category = @category)
                    AND (@deals = 0 OR p.discount_amount > 0)
                    AND (@keyword IS NULL OR CHARINDEX(@keyword, b.business_name) > 0
                         OR CHARINDEX(@keyword, p.name) > 0)
              )
            ORDER BY
                     CASE WHEN @sort = 'rated' THEN ratings.avg_rating END DESC,
                     CASE WHEN @sort = 'fast' THEN business.expected_delivery_time END,
                     CASE WHEN @sort = 'name' AND b.business_name = @keyword THEN 0
                          WHEN @sort = 'name' AND CHARINDEX(@keyword, b.business_name) = 1 THEN 1 ELSE 2 END,
                     b.business_name, b.business_id;
            """, ct, Text("@zone", zone, 50), Flag("@all_areas", allAreas), Flag("@open_only", openOnly), Flag("@deals", deals == "1"),
            Text("@keyword", term, 100), Text("@category", selection, 50), Text("@sort", sort, 10));

        var cards = string.Concat(matches.Select(b =>
        {
            bool local = b.Text("zone_name") == zone;
            bool isOpen = b.Flag("is_open");
            string rating = b.Number("ratings_count") == 0 ? "New" : $"★ {Number(b, "avg_rating"):0.0} ({b.Number("ratings_count")})";
            string url = $"/shop/business/{b.Number("business_id")}";
            return $"""
                <article class='store-card{(b.Text("business_type") == "Pharmacy" ? " pharmacy" : "")}'>
                    <a class='cover' href='{url}' aria-label='{Encode(b.Text("business_name"))}'>
                        {StoreImage(b.Text("business_name"))}
                        {(Number(b, "saving") > 0 ? $"<strong>Save up to {EGP(Number(b, "saving"))}</strong>" : "")}
                    </a>
                    <div class='store-card-top'><span>{Encode(b.Text("business_type"))}</span>
                        <span class='store-status{(isOpen ? " open" : "")}'>{(isOpen ? "Open" : "Closed")}</span></div>
                    <h3><a href='{url}'>{Encode(b.Text("business_name"))}</a></h3>
                    <p>{Encode(b.Text("zone_name"))} · {Encode(rating)}</p>
                    <div class='store-card-foot'><span>{(local ? $"Est. {b.Number("expected_delivery_time")} min" : "Outside your delivery area")}</span>
                        {Link(url, "View store", "text-link")}</div>
                </article>
                """;
        }));
        content += $"<section aria-labelledby='store-results'><h2 id='store-results'>{matches.Count} {(matches.Count == 1 ? "store" : "stores")}</h2>" +
            (matches.Count == 0 ? Panel("No matching stores", "<p>Try another name, area, or category.</p>" + Link("/shop", "Reset filters")) :
                $"<div class='role-grid catalog-grid'>{cards}</div>") + "</section>";
        return html.Page(ctx, "Browse stores", content);
    }

    private static string BrowseSelect(string label, string name, IEnumerable<(string Value, string Label)> options, string selected) =>
        $"<label>{Encode(label)}<select name='{Encode(name)}'>" +
        string.Concat(options.Select(option => $"<option value='{Encode(option.Value)}'{(option.Value == selected ? " selected" : "")}>{Encode(option.Label)}</option>")) +
        "</select></label>";

    private static async Task<int> ActiveCart(HttpContext ctx, Database db) =>
        (await db.QueryAsync("SELECT dbo.h_MyActiveCart(@id) AS cart_id", ctx.RequestAborted, Int("@id", UserId(ctx)))).Single().Number("cart_id");

    // Says which item blocks the checkout, and why.
    private static string Problem(Row row) =>
        !row.Flag("is_available") ? "<p class='status'>Not available now. Remove it to check out.</p>" :
        row.Number("stock") == 0 ? "<p class='status'>Sold out. Remove it to check out.</p>" :
        row.Number("stock") < row.Number("quantity") ? $"<p class='status'>Only {row.Number("stock")} left</p>" : "";

    private static string CartLine(Row row, string action = "", string problem = "") => $"""
        <article class='saved line'>
            {ProductImage(row.Text("product_name"))}
            <div><small>{Encode(row.Text("business_name"))}</small>
            <h3>{Encode(row.Text("product_name"))}</h3>
            {row.Number("quantity")} × {EGP(Number(row, "unit_price"))}
            <div class='muted'>{Encode(row.Text("notes"))}</div>{problem}</div>
            <div><strong>{EGP(Number(row, "line_total"))}</strong>{action}</div>
        </article>
        """;

    private static string QuantityControls(HttpContext ctx, Html html, Row row)
    {
        int quantity = row.Number("quantity"), product = row.Number("product_id");
        var name = row.Text("product_name");
        string Step(int to, string label, string aria) =>
            html.Post(ctx, "/shop/cart", Hidden("action", "set") + Hidden("product_id", product) + Hidden("quantity", to), label,
                ariaLabel: aria, formClass: "qty-step");
        return "<div class='qty' role='group' aria-label='" + Encode("Quantity of " + name) + "'>" +
            Step(quantity - 1, "−", quantity == 1 ? $"Remove {name}" : $"One less {name}") +
            $"<output aria-live='polite'>{quantity}</output>" +
            (quantity < 10 ? Step(quantity + 1, "+", $"One more {name}") : "") + "</div>";
    }

    private static async Task<IResult> Cart(HttpContext ctx, Html html, Database db)
    {
        var ct = ctx.RequestAborted;
        var content = Heading("Customer", "My cart", "Review your items and choose how to pay.") +
            Message(ctx, ("created", "Cart created."), ("added", "Product added to your cart."), ("removed", "Product removed."), ("updated", "Quantity updated."),
            ("reordered", "The available items of that order were copied into a new cart for the address you chose, and it is now your active address. Review them before checking out."));
        if (Profile(ctx).Number("active_address_id") == 0)
            return html.Page(ctx, "My cart", content + Notice("Choose an active address first.") + Link("/shop/addresses", "Manage addresses"));
        int cart = await ActiveCart(ctx, db);
        var items = await db.QueryAsync("SELECT * FROM dbo.h_CartItems(@cart) ORDER BY business_name, product_name", ct, Int("@cart", cart));
        if (items.Count == 0) return html.Page(ctx, "My cart", content + Panel("Your cart is empty", Link("/shop", "Find products", "button")));
        content += "<div class='checkout'><div>" + string.Concat(items.Select(row =>
            CartLine(row, QuantityControls(ctx, html, row) +
                html.Post(ctx, "/shop/cart", Hidden("action", "remove") + Hidden("product_id", row.Number("product_id")), "Remove item"), Problem(row))));
        content += $"<div class='sum'>Subtotal <strong>{EGP(items.Sum(row => Number(row, "line_total")))}</strong></div>" +
            Link("/shop", "Continue shopping", "text-link") + "</div><div>";
        var cards = await MyCards(ctx, db);
        var vouchers = await db.QueryAsync("SELECT * FROM dbo.h_MyVouchers(@id) ORDER BY expiry_date, promo_code", ct, Int("@id", UserId(ctx)));
        content += Panel("Payment", html.Post(ctx, "/shop/checkout/review", Pick("Payment method", "method", "Cash", "Card", "Wallet") +
            Optional("Saved card", "card", cards.Select(c => (c.Text("card_id"), (c.Text("brand") is "Card" or "" ? "" : c.Text("brand") + " ") + "•••• " + c.Text("last_four_digits") + " · " + c.Text("card_holder_name"))), "No card") +
            Optional("Voucher", "voucher", vouchers.Select(v => (v.Text("voucher_id"), v.Text("promo_code") + " · " +
                (v.Flag("is_percentage") ? $"{Number(v, "amount"):0.##}% off" : EGP(Number(v, "amount")) + " off") +
                " · until " + Format(v.GetValueOrDefault("expiry_date")))), vouchers.Count == 0 ? "No vouchers yet" : "No voucher"), "Review order") +
            Link("/shop/cards", "Manage saved cards", "text-link")) + "</div></div>";
        return html.Page(ctx, "My cart", content);
    }

    private static async Task<IResult> MutateCart(HttpContext ctx, Database db)
    {
        var ct = ctx.RequestAborted;
        var form = await ctx.Request.ReadFormAsync(ct);
        var action = form.Field("action");
        int cart = await ActiveCart(ctx, db);
        if (action == "create")
            return Done("/shop/cart", await db.ExecuteAsync("dbo.Create_Cart", ct, Int("@customer_id", UserId(ctx))), "created");
        if (!Positive(form.Field("product_id"), out int product)) return Done("/shop/cart", -1, "added", action == "remove" ? "removed" : "added-item");
        if (action == "remove" && cart > 0)
            return Done("/shop/cart", await db.ExecuteAsync("dbo.Remove_From_Cart", ct, Int("@cart_id", cart), Int("@product_id", product)), "removed");
        if (action == "set" && cart > 0)
            return !int.TryParse(form.Field("quantity"), out int wanted) || wanted is < 0 or > 10
                ? Done("/shop/cart", -1, "updated")
                : Done("/shop/cart", await db.ExecuteAsync("dbo.Set_Cart_Quantity", ct, Int("@cart_id", cart), Int("@product_id", product),
                    Int("@quantity", wanted)), wanted == 0 ? "removed" : "updated");
        if (action != "add" || !Positive(form.Field("quantity"), out int quantity) || quantity > 10 || !form.Size("notes", 255, true))
            return Done("/shop/cart", -1, "added", "added-item");
        if (cart == 0)
        {
            int created = await db.ExecuteAsync("dbo.Create_Cart", ct, Int("@customer_id", UserId(ctx)));
            if (created != 0 && created != -2) return Done("/shop/cart", created, "created");
            cart = await ActiveCart(ctx, db);
            if (cart == 0) return Done("/shop/cart", -4, "added", "added-item");
        }
        var code = await db.ExecuteAsync("dbo.Add_To_Cart", ct, Int("@cart_id", cart), Int("@product_id", product),
            Int("@quantity", quantity), Text("@notes", form.Field("notes"), 255));
        // Quick add from a store menu returns to that menu.
        var back = form.Field("back");
        if (System.Text.RegularExpressions.Regex.IsMatch(back, "^/shop/business/[0-9]+$")) return Done(back, code, "added", "added-item");
        return Done("/shop/cart", code, "added", "added-item");
    }

    private static Task<List<Row>> MyCards(HttpContext ctx, Database db) =>
        db.QueryAsync("SELECT * FROM dbo.h_MyCards(@id) ORDER BY expiration_date DESC", ctx.RequestAborted, Int("@id", UserId(ctx)));

    private static async Task<IResult> Cards(HttpContext ctx, Html html, Database db)
    {
        var saved = await MyCards(ctx, db);
        var fields = Input("Cardholder name", "holder", 100) +
            Input("16-digit card number", "number", 16, "password", extra: "inputmode='numeric' pattern='[0-9]{16}' autocomplete='off'") +
            Input("Expiration date", "expires", type: "date", extra: $"min='{Clock.Today:yyyy-MM-dd}'");
        return html.Page(ctx, "Saved cards", Heading("Customer", "Saved cards", "Dawra keeps only the brand and last four digits of a card, never the full number.") +
            Message(ctx, ("saved", "Card saved.")) + Table("My cards", saved, ("card_holder_name", "Cardholder"), ("brand", "Brand"), ("last_four_digits", "Last four digits"),
                ("expiration_date", "Expires")) + Panel("Add a card", html.Post(ctx, "/shop/cards", fields, "Save card")));
    }

    private static async Task<IResult> AddCard(HttpContext ctx, Database db)
    {
        var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
        string number = form.Field("number");
        if (number.Length != 16 || !number.All(char.IsAsciiDigit) || !form.Size("holder", 100) || !IsoDate(form.Field("expires"), out var expires))
            return Done("/shop/cards", -1, "saved", "saved-card");
        return Done("/shop/cards", await db.ExecuteAsync("dbo.Add_Card", ctx.RequestAborted, Int("@customer_id", UserId(ctx)),
            Text("@card_no", number, 16, true), Text("@card_holder_name", form.Field("holder"), 100), Date("@expiration_date", expires)), "saved", "saved-card");
    }

    private sealed record Quote(int Customer, int Cart, int? Voucher, string Method, int? Card, string Items, decimal Total, string Address, int Zone);

    private static async Task<IResult> Review(HttpContext ctx, Html html, Database db, IDataProtectionProvider protection)
    {
        var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
        string method = form.Field("method");
        if (method is not ("Cash" or "Card" or "Wallet")) return Done("/shop/cart", -12, "placed", "checkout");
        int? card = Positive(form.Field("card"), out int cardId) ? cardId : null;
        int? voucher = Positive(form.Field("voucher"), out int voucherId) ? voucherId : null;
        if (method == "Card" && card is null) return Done("/shop/cart", -7, "placed", "checkout");
        if (method != "Card") card = null;
        int cart = await ActiveCart(ctx, db);
        if (cart == 0) return Done("/shop/cart", -9, "placed", "checkout");
        var ct = ctx.RequestAborted;
        if (card is not null && !(await MyCards(ctx, db)).Any(c => c.Number("card_id") == card)) return Done("/shop/cart", -7, "placed", "checkout");
        var chosen = voucher is null ? null : (await db.QueryAsync("SELECT promo_code FROM dbo.h_MyVouchers(@id) WHERE voucher_id=@voucher", ct,
            Int("@id", UserId(ctx)), Id("@voucher", voucher))).SingleOrDefault();
        if (voucher is not null && chosen is null) return Done("/shop/cart", -1, "placed", "checkout");
        var (items, subtotal, fee, discount) = await ReadQuote(ctx, db, cart, voucher);
        if (subtotal > 99999999.99m) return Done("/shop/cart", -11, "placed", "checkout");
        if (items.Count == 0) return Done("/shop/cart", -9, "placed", "checkout");
        var groups = items.GroupBy(r => r.Number("business_id")).ToArray();
        var total = subtotal + fee * groups.Length - discount;
        if (total > 99999999.99m) return Done("/shop/cart", -11, "placed", "checkout");
        var quote = new Quote(UserId(ctx), cart, voucher, method, card, QuoteItems(items), total,
            Profile(ctx).Text("active_address"), Profile(ctx).Number("active_zone_id"));
        string token = protection.CreateProtector("Shop.Checkout.v2").ToTimeLimitedDataProtector().Protect(JsonSerializer.Serialize(quote), TimeSpan.FromMinutes(10));
        var lines = string.Concat(items.Select(item => CartLine(item)));
        var wallet = Number(Profile(ctx), "wallet_balance");
        bool walletShort = method == "Wallet" && wallet < total;
        var summary = Panel("Order total", $"""
            <div class='sum'>Products <span>{EGP(subtotal)}</span></div>
            <div class='sum'>Delivery · {groups.Length} {(groups.Length == 1 ? "store" : "stores")} <span>{EGP(fee * groups.Length)}</span></div>
            """ + (chosen is null ? "" : $"<div class='sum saving'>Voucher {Encode(chosen.Text("promo_code"))} <span>−{EGP(discount)}</span></div>") + $"""
            <div class='sum'>Total · {Encode(method)} <strong>{EGP(total)}</strong></div>
            """ + (method == "Wallet" ? $"<p class='muted'>Wallet balance {EGP(wallet)}</p>" : "") +
            (walletShort ? Notice("Your wallet balance does not cover this total. Go back and pay Cash or by card.") + Link("/shop/cart", "← Back to cart", "button")
                : html.Post(ctx, "/shop/checkout/place", Hidden("quote", token), "Place order")));
        return html.Page(ctx, "Review order", Heading("Checkout", "Review your order", Profile(ctx).Text("active_address")) +
            $"<div class='checkout'><div>{lines}{Link("/shop/cart", "← Back to cart", "text-link")}</div>{summary}</div>");
    }

    private static async Task<(List<Row> Items, decimal Subtotal, decimal Fee, decimal Discount)> ReadQuote(HttpContext ctx, Database db, int cart, int? voucher)
    {
        var ct = ctx.RequestAborted;
        var items = await db.QueryAsync("SELECT * FROM dbo.h_CartItems(@id) ORDER BY business_id, product_id", ct, Int("@id", cart));
        var subtotal = items.Sum(i => Number(i, "line_total"));
        if (subtotal > 99999999.99m) return ([], subtotal, 0, 0);
        var amounts = (await db.QueryAsync("""
            SELECT delivery_fee, dbo.Calculate_Voucher_Discount(@voucher, @subtotal) AS discount
            FROM dbo.h_ZoneList WHERE zone_id=@zone;
            """, ct, Id("@voucher", voucher), Money("@subtotal", subtotal), Int("@zone", Profile(ctx).Number("active_zone_id")))).Single();
        return (items, subtotal, Number(amounts, "delivery_fee"), Number(amounts, "discount"));
    }

    private static string QuoteItems(List<Row> items) => JsonSerializer.Serialize(items.Select(i => new
    {
        Product = i.Number("product_id"), Business = i.Number("business_id"), Quantity = i.Number("quantity"),
        Price = Number(i, "unit_price"), Notes = i.Text("notes")
    }));

    private static async Task<IResult> Place(HttpContext ctx, Database db, IDataProtectionProvider protection)
    {
        var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
        Quote? quote;
        try
        {
            quote = JsonSerializer.Deserialize<Quote>(protection.CreateProtector("Shop.Checkout.v2").ToTimeLimitedDataProtector().Unprotect(form.Field("quote")));
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or JsonException)
        {
            return Done("/shop/cart", -13, "placed", "checkout");
        }
        if (quote is null || quote.Customer != UserId(ctx)) return Done("/shop/cart", -13, "placed", "checkout");
        var code = await db.ExecuteAsync("dbo.Checkout_Cart", ctx.RequestAborted, Int("@cart_id", quote.Cart), Id("@voucher_id", quote.Voucher),
            Text("@payment_method", quote.Method, 20), Id("@card_id", quote.Card),
            Money("@expected_total", quote.Total), Int("@expected_customer", quote.Customer), Int("@expected_zone", quote.Zone),
            Text("@expected_address", quote.Address, 150),
            new Microsoft.Data.SqlClient.SqlParameter("@expected_items", System.Data.SqlDbType.NVarChar, -1) { Value = quote.Items });
        // The same form sent twice: the first one already placed this order.
        if (code == -4 && (await db.QueryAsync("SELECT 1 AS placed FROM dbo.Orders WHERE cart_id = @cart", ctx.RequestAborted, Int("@cart", quote.Cart))).Count > 0)
            code = 0;
        return code == 0 ? Done("/shop/orders", 0, "placed") : Done("/shop/cart", code, "placed", "checkout");
    }

    private static string FavoriteForm(HttpContext ctx, Html html, int item, string type, bool saved, int? business = null) =>
        html.Post(ctx, "/shop/favorites", Hidden("item_id", item) + Hidden("item_type", type) + Hidden("business_id", business) +
            Hidden("source", ctx.Request.Path.StartsWithSegments("/shop/product") ? "product" : ""), saved ? "Remove favorite" : "♡ Save " + type.ToLowerInvariant());

    private static async Task<IResult> Favorites(HttpContext ctx, Html html, Database db)
    {
        var ct = ctx.RequestAborted;
        var favorite = await db.QueryAsync("SELECT * FROM dbo.My_Favorites(@id) ORDER BY business_name, product_name", ct, Int("@id", UserId(ctx)));
        var recommended = await db.QueryAsync("SELECT * FROM dbo.Recommended_Products(@id)", ct, Int("@id", UserId(ctx)));
        var content = Heading("Customer", "Favorites", "See saved products and recommendations from your order history.") +
            Message(ctx, ("favorite", "Favorites updated."));
        var stores = await db.QueryAsync("""
            SELECT b.business_id, b.name, b.status FROM dbo.Favorite_Business f
            JOIN dbo.Business b ON b.business_id = f.business_id
            WHERE f.customer_id = @id ORDER BY b.name
            """, ct, Int("@id", UserId(ctx)));
        content += "<h2>Saved stores</h2>";
        if (stores.Count == 0) content += "<p>Save a store from its menu to find it here.</p>";
        foreach (var store in stores)
        {
            int id = store.Number("business_id");
            var name = store.Text("name");
            content += "<article class='saved'>" + StoreImage(name) +
                (store.Text("status") == "Active" ? Link($"/shop/business/{id}", name, "text-link") : Encode(name) + " · Unavailable") +
                FavoriteForm(ctx, html, id, "Business", true) + "</article>";
        }
        content += "<h2>Saved products</h2>";
        if (favorite.Count == 0) content += "<p>No saved products yet.</p>" + Link("/shop", "Browse stores");
        foreach (var product in favorite)
        {
            int id = product.Number("product_id");
            var name = product.Text("product_name");
            content += "<article class='saved'>" + ProductImage(name) +
                (product.Flag("is_orderable") ? Link($"/shop/product/{id}", name, "text-link") : Encode(name) + " · Unavailable") +
                FavoriteForm(ctx, html, id, "Product", true) + "</article>";
        }
        if (recommended.Count > 0)
        {
            content += "<h2>Recommended products</h2><div class='menu'>";
            foreach (var row in recommended)
                content += $"<a class='dish' href='/shop/product/{row.Number("product_id")}'>{ProductImage(row.Text("product_name"))}" +
                    $"<div><small>{Encode(row.Text("business_name"))}</small><h3>{Encode(row.Text("product_name"))}</h3>" +
                    $"{EGP(Number(row, "final_price"))}</div></a>";
            content += "</div>";
        }
        return html.Page(ctx, "Favorites", content);
    }

    private static async Task<IResult> ToggleFavorite(HttpContext ctx, Database db)
    {
        var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
        var type = form.Field("item_type");
        if (type is not ("Business" or "Product") || !Positive(form.Field("item_id"), out int item)) return Done("/shop/favorites", -1, "favorite");
        var code = await db.ExecuteAsync("dbo.Toggle_Favorite", ctx.RequestAborted, Int("@customer_id", UserId(ctx)), Int("@item_id", item), Text("@item_type", type, 20));
        var path = Positive(form.Field("business_id"), out int business) ? $"/shop/business/{business}" : "/shop/favorites";
        if (type == "Product" && form.Field("source") == "product") path = $"/shop/product/{item}";
        return Done(path, code, "favorite");
    }
}
