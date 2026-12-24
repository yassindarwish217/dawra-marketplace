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
        if (profile.Number("active_zone_id") == 0)
            return html.Page(ctx, "Browse", Heading("What’s nearby?") + Panel("Set a delivery address",
                "<p>Choose an address to see which businesses can deliver to you.</p>" + Link("/shop/addresses", "Manage addresses", "button")));

        var term = keyword?.Trim() is { Length: > 0 } typed ? typed : null;
        var selection = category?.Trim() is { Length: > 0 } chosen ? chosen : null;
        if (term?.Length > 100 || selection?.Length > 50)
            return html.Page(ctx, "Browse", Heading("What’s nearby?") + Notice("Try a shorter name or choose a product category.") + Link("/shop", "Back to browse"), 400);

        bool allAreas = area == "all" || (area != "local" && selection is not null && term is null);
        bool openOnly = open == "1", dealsOnly = deals == "1";
        sort = sort is "rated" or "fast" ? sort : "name";
        var ct = ctx.RequestAborted;

        // One round plate for each kind of food in the area: meals, what goes with them, then pharmacy products.
        var kinds = await db.QueryAsync("""
            SELECT p.category, COUNT(DISTINCT p.business_id) AS stores, COUNT(r.business_id) AS dishes, MIN(sample.image) AS image
            FROM dbo.Product p JOIN dbo.Business b ON b.business_id = p.business_id JOIN dbo.Zone z ON z.zone_id = b.zone_id
            LEFT JOIN dbo.Restaurant r ON r.business_id = b.business_id
            OUTER APPLY (SELECT TOP 1 s.image FROM dbo.Product s WHERE s.category = p.category AND s.image IS NOT NULL
                         ORDER BY CASE WHEN s.business_id = b.business_id THEN 0 ELSE 1 END, s.product_id) sample
            WHERE p.is_available = 1 AND p.stock > 0 AND b.status = 'Active' AND (@all_areas = 1 OR z.zone_name = @zone OR p.category = @category)
            GROUP BY p.category ORDER BY COUNT(DISTINCT p.business_id) DESC, p.category
            """, ct, Text("@zone", zone, 50), Flag("@all_areas", allAreas), Text("@category", selection, 50));
        string Address(string? food)
        {
            var query = new List<string>();
            void Add(string key, string? value) { if (value is not null) query.Add(key + "=" + Uri.EscapeDataString(value)); }
            Add("keyword", term); Add("category", food);
            Add("area", allAreas && area == "all" ? "all" : food is null ? null : "local");
            Add("sort", sort == "name" ? null : sort); Add("open", openOnly ? "1" : null); Add("deals", dealsOnly ? "1" : null);
            return "/shop" + (query.Count == 0 ? "" : "?" + string.Join("&", query));
        }
        var plates = string.Concat(kinds.OrderBy(k => k.Number("dishes") == 0 ? 2 : MenuOrder(k.Text("category")) > 0 || k.Text("category") is "Starters" or "Salads" or "Soups" ? 1 : 0).Select(k =>
        {
            var kind = k.Text("category");
            bool picked = string.Equals(kind, selection, StringComparison.OrdinalIgnoreCase);
            return $"<a href='{Encode(Address(picked ? null : kind))}'{(picked ? " aria-current='true'" : "")}>{Plate(k, "plate", lazy: false)}<span>{Encode(kind)}</span></a>";
        }));
        int filters = (allAreas ? 1 : 0) + (sort != "name" ? 1 : 0) + (openOnly ? 1 : 0) + (dealsOnly ? 1 : 0);
        string content = $"""
            <a class='address' href='/shop/addresses'>{Icon("pin")}<span class='address-text'><span>Delivering to</span> <strong>{Encode(zone)}</strong> <span class='street' dir='auto'>{Encode(profile.Text("active_address"))}</span></span><span class='change'>Change</span></a>
            <form class='finder' method='get' action='/shop'>
              {(selection is null ? "" : Hidden("category", selection))}
              <label class='search'><span class='hidden-label'>Search dishes and stores</span><input type='search' name='keyword' maxlength='100' {Value(term)} placeholder='Search dishes and stores'></label>
              <button type='submit' class='search-go' aria-label='Search'>{Icon("search")}</button>
              <details class='filters'>
                <summary>{Icon("filter")}<span>Filters</span>{(filters > 0 ? $"<span class='badge'>{filters}</span>" : "")}</summary>
                <div class='filter-box'>
                  {BrowseSelect("Delivery area", "area", [("local", "My area"), ("all", "All areas")], allAreas ? "all" : "local")}
                  {BrowseSelect("Sort by", "sort", [("name", "Name"), ("rated", "Top rated"), ("fast", "Shortest delivery estimate")], sort)}
                  <label class='check'><input type='checkbox' name='open' value='1'{(openOnly ? " checked" : "")}> Open now</label>
                  <label class='check'><input type='checkbox' name='deals' value='1'{(dealsOnly ? " checked" : "")}> Offers only</label>
                  <div class='actions'><button type='submit'>Apply filters</button>{Link("/shop", "Reset", "text-link")}</div>
                </div>
              </details>
            </form>
            """ + (plates.Length == 0 ? "" : $"<nav class='plates' aria-label='Kinds of food'>{plates}</nav>");

        // Arabic is compared the way people type it: without hamza, and with ه for ة and ي for ى.
        var matches = await db.QueryAsync(StoreCards + """

            WHERE b.status = 'Active'
              AND (@all_areas = 1 OR z.zone_name = @zone)
              AND (@open_only = 0 OR availability.is_open = 1)
              AND EXISTS (
                  SELECT 1 FROM dbo.Product p WHERE p.business_id = b.business_id
                    AND p.is_available = 1 AND p.stock > 0 AND (@category IS NULL OR p.category = @category)
                    AND (@deals = 0 OR p.discount_amount > 0)
                    AND (@keyword IS NULL OR CHARINDEX(@keyword, b.name) > 0 OR CHARINDEX(@keyword, p.name) > 0
                         OR CHARINDEX(@keyword, p.category) > 0 OR CHARINDEX(@keyword, r.cuisine_type) > 0
                         OR CHARINDEX(@arabic, TRANSLATE(b.name_ar, N'أإآىة', N'ااايه')) > 0
                         OR CHARINDEX(@arabic, TRANSLATE(p.name_ar, N'أإآىة', N'ااايه')) > 0
                         OR EXISTS (SELECT 1 FROM STRING_SPLIT(@kinds, '|') kind WHERE kind.value IN (p.category, r.cuisine_type, r.food_category)))
              )
            ORDER BY availability.is_open DESC,
                     CASE WHEN @sort = 'rated' THEN ratings.avg_rating END DESC,
                     CASE WHEN @sort = 'fast' THEN b.expected_delivery_time END,
                     CASE WHEN @sort = 'name' AND b.name = @keyword THEN 0
                          WHEN @sort = 'name' AND CHARINDEX(@keyword, b.name) = 1 THEN 1 ELSE 2 END,
                     CASE WHEN r.business_id IS NULL THEN 1 ELSE 0 END, b.name, b.business_id;
            """, ct, Text("@zone", zone, 50), Flag("@all_areas", allAreas), Flag("@open_only", openOnly), Flag("@deals", dealsOnly),
            Text("@keyword", term, 100), Text("@arabic", term is null ? null : Localizer.Plain(term), 100),
            Text("@kinds", term is null ? null : Localizer.KindsNamed(term), 4000), Text("@category", selection, 50), Text("@sort", sort, 10));

        content += $"<section aria-labelledby='store-results'><div class='results-title'><h1 id='store-results'>{(term is null && selection is null ? "What’s nearby?" : Encode(selection ?? term))}</h1>" +
            $"<span>{matches.Count} {(matches.Count == 1 ? "store" : "stores")}</span></div>" +
            (matches.Count == 0 ? Panel("No matching stores", "<p>Try another name, area, or category.</p>" + Link("/shop", "Show all stores", "button")) :
                "<div class='stores'>" + string.Concat(matches.Select((store, i) => StoreCard(ctx, store, $"/shop/business/{store.Number("business_id")}", zone, lazy: i > 2))) + "</div>") + "</section>";
        return html.Page(ctx, "Browse stores", content + await CartBar(ctx, db));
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
        row.Number("stock") < row.Number("quantity") ? $"<p class='status'>Only {row.Number("stock")} left</p>" :
        !row.Flag("is_open") ? $"<p class='status'>Closed, opens at {Format(row["opening_hour"])}</p>" : "";

    private static string CartLine(HttpContext ctx, Row row, string action = "", string problem = "") => $"""
        <article class='line'>
          {Plate(row, "plate small")}
          <div class='line-text'><h3>{Encode(Name(ctx, row, "product_name"))}</h3>
            <span class='muted'>{row.Number("quantity")} × {EGP(Number(row, "unit_price"))}</span>
            {(row.Text("notes") is { Length: > 0 } notes ? $"<span class='note'>{Encode(notes)}</span>" : "")}{problem}</div>
          <strong class='line-total'>{EGP(Number(row, "line_total"))}</strong>{(action.Length == 0 ? "" : $"<div class='line-actions'>{action}</div>")}
        </article>
        """;

    // Each store cooks and sends its own part, so the lines are kept together by store.
    private static string LinesByStore(HttpContext ctx, IEnumerable<Row> items, Func<Row, string> line) =>
        string.Concat(items.GroupBy(row => row.Number("business_id")).Select(store =>
            $"<section class='store-lines'><h2>{Encode(Name(ctx, store.First(), "business_name"))}</h2>{string.Concat(store.Select(line))}</section>"));

    private static string QuantityControls(HttpContext ctx, Html html, Row row)
    {
        int quantity = row.Number("quantity"), product = row.Number("product_id");
        var name = Name(ctx, row, "product_name");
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
        var content = Heading("My cart", "Review your items and choose how to pay.") +
            Message(ctx, ("created", "Cart created."), ("added", "Product added to your cart."), ("removed", "Product removed."), ("updated", "Quantity updated."),
            ("reordered", "The available items of that order were copied into a new cart for the address you chose, and it is now your active address. Review them before checking out."));
        if (Profile(ctx).Number("active_address_id") == 0)
            return html.Page(ctx, "My cart", content + Notice("Choose an active address first.") + Link("/shop/addresses", "Manage addresses"));
        int cart = await ActiveCart(ctx, db);
        var items = await db.QueryAsync("SELECT * FROM dbo.h_CartItems(@cart) ORDER BY business_name, business_id, product_name", ct, Int("@cart", cart));
        if (items.Count == 0) return html.Page(ctx, "My cart", content + Panel("Your cart is empty", "<p>Choose a restaurant and add what you like.</p>" + Link("/shop", "Browse stores", "button")));
        int stores = items.Select(row => row.Number("business_id")).Distinct().Count();
        var subtotal = items.Sum(row => Number(row, "line_total"));
        var fee = Number((await db.QueryAsync("SELECT delivery_fee FROM dbo.h_ZoneList WHERE zone_id = @zone", ct,
            Int("@zone", Profile(ctx).Number("active_zone_id")))).Single(), "delivery_fee") * stores;
        content += "<div class='checkout'><div>" + LinesByStore(ctx, items, row => CartLine(ctx, row, QuantityControls(ctx, html, row) +
                html.Post(ctx, "/shop/cart", Hidden("action", "remove") + Hidden("product_id", row.Number("product_id")), "Remove item", formClass: "quiet"), Problem(row))) +
            Link("/shop", "Continue shopping", "text-link") + "</div>";
        var cards = await MyCards(ctx, db);
        var vouchers = await db.QueryAsync("SELECT * FROM dbo.h_MyVouchers(@id) ORDER BY expiry_date, promo_code", ct, Int("@id", UserId(ctx)));
        var methods = "<fieldset class='choices'><legend>Payment method</legend>" + string.Concat(new[] { "Cash", "Card", "Wallet" }.Select(method =>
            $"<label><input type='radio' name='method' value='{method}' required{(method == "Cash" ? " checked" : "")}><span>{method}</span></label>")) + "</fieldset>";
        content += "<aside class='panel summary'><h2>Order total</h2>" +
            $"<div class='sum'><span>Products</span> <span>{EGP(subtotal)}</span></div>" +
            $"<div class='sum'><span>Delivery · {stores} {(stores == 1 ? "store" : "stores")}</span> <span>{EGP(fee)}</span></div>" +
            $"<div class='sum total'><span>Total</span> <strong>{EGP(subtotal + fee)}</strong></div>" +
            html.Post(ctx, "/shop/checkout/review", methods +
            Optional("Saved card", "card", cards.Select(c => (c.Text("card_id"), (c.Text("brand") is "Card" or "" ? "" : c.Text("brand") + " ") + "•••• " + c.Text("last_four_digits") + " · " + c.Text("card_holder_name"))), "No card") +
            Optional("Voucher", "voucher", vouchers.Select(v => (v.Text("voucher_id"), v.Text("promo_code") + " · " +
                (v.Flag("is_percentage") ? $"{Number(v, "amount"):0.##}% off" : EGP(Number(v, "amount")) + " off") +
                " · until " + Format(v.GetValueOrDefault("expiry_date")))), vouchers.Count == 0 ? "No vouchers yet" : "No voucher"), "Review order", formClass: "main-action") +
            Link("/shop/cards", "Manage saved cards", "text-link") + "</aside></div>";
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
        return html.Page(ctx, "Saved cards", Heading("Saved cards", "Dawra keeps only the brand and last four digits of a card, never the full number.") +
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
        // The cart names each of these beside its item, so say it before the review and not after "Place order".
        if (items.Any(i => !i.Flag("is_available") || !i.Flag("is_open"))) return Done("/shop/cart", -4, "placed", "checkout");
        if (items.Any(i => i.Number("stock") < i.Number("quantity"))) return Done("/shop/cart", -6, "placed", "checkout");
        var groups = items.GroupBy(r => r.Number("business_id")).ToArray();
        var total = subtotal + fee * groups.Length - discount;
        if (total > 99999999.99m) return Done("/shop/cart", -11, "placed", "checkout");
        var quote = new Quote(UserId(ctx), cart, voucher, method, card, QuoteItems(items), total,
            Profile(ctx).Text("active_address"), Profile(ctx).Number("active_zone_id"));
        string token = protection.CreateProtector("Shop.Checkout.v2").ToTimeLimitedDataProtector().Protect(JsonSerializer.Serialize(quote), TimeSpan.FromMinutes(10));
        var lines = LinesByStore(ctx, items, item => CartLine(ctx, item));
        var wallet = Number(Profile(ctx), "wallet_balance");
        bool walletShort = method == "Wallet" && wallet < total;
        var summary = "<aside class='panel summary'><h2>Order total</h2>" + $"""
            <div class='sum'><span>Products</span> <span>{EGP(subtotal)}</span></div>
            <div class='sum'><span>Delivery · {groups.Length} {(groups.Length == 1 ? "store" : "stores")}</span> <span>{EGP(fee * groups.Length)}</span></div>
            """ + (chosen is null ? "" : $"<div class='sum saving'><span>Voucher {Encode(chosen.Text("promo_code"))}</span> <span>−{EGP(discount)}</span></div>") + $"""
            <div class='sum total'><span>Total · {Encode(method)}</span> <strong>{EGP(total)}</strong></div>
            """ + (method == "Wallet" ? $"<p class='muted'>Wallet balance {EGP(wallet)}</p>" : "") +
            (walletShort ? Notice("Your wallet balance does not cover this total. Go back and pay Cash or by card.") + Link("/shop/cart", "← Back to cart", "button")
                : html.Post(ctx, "/shop/checkout/place", Hidden("quote", token), "Place order", formClass: "main-action")) + "</aside>";
        return html.Page(ctx, "Review order", Heading("Review your order") +
            $"<div class='checkout'><div><p class='address still'>{Icon("pin")}<span class='address-text'><span>Delivering to</span> <strong>{Encode(Profile(ctx).Text("active_zone"))}</strong> <span class='street' dir='auto'>{Encode(Profile(ctx).Text("active_address"))}</span></span></p>" +
            $"{lines}{Link("/shop/cart", "← Back to cart", "text-link")}</div>{summary}</div>");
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
            Hidden("source", ctx.Request.Path.StartsWithSegments("/shop/product") ? "product" : ""), saved ? "Saved" : "Save",
            ariaLabel: saved ? "Remove from favorites" : "Add to favorites", formClass: "favorite" + (saved ? " on" : ""));

    private static async Task<IResult> Favorites(HttpContext ctx, Html html, Database db)
    {
        var ct = ctx.RequestAborted;
        var favorite = await db.QueryAsync("SELECT * FROM dbo.My_Favorites(@id) ORDER BY business_name, product_name", ct, Int("@id", UserId(ctx)));
        var recommended = await db.QueryAsync("SELECT * FROM dbo.Recommended_Products(@id)", ct, Int("@id", UserId(ctx)));
        var content = Heading("Favorites", "See saved products and recommendations from your order history.") +
            Message(ctx, ("favorite", "Favorites updated."));
        var stores = await db.QueryAsync("""
            SELECT b.business_id, b.name, b.name_ar, b.image, b.status FROM dbo.Favorite_Business f
            JOIN dbo.Business b ON b.business_id = f.business_id
            WHERE f.customer_id = @id ORDER BY b.name
            """, ct, Int("@id", UserId(ctx)));
        string Saved(Row row, int id, string type, string key, string url, bool available)
        {
            var name = Encode(Name(ctx, row, key));
            return $"<article class='saved'>{Plate(row, "plate small")}<h3>{(available ? $"<a href='{url}/{id}'>{name}</a>" : name + " <small>Unavailable</small>")}</h3>" +
                FavoriteForm(ctx, html, id, type, true) + "</article>";
        }
        content += "<section><h2>Saved stores</h2>" + (stores.Count == 0 ? "<p class='muted'>Save a store from its menu to find it here.</p>" :
            "<div class='saved-list'>" + string.Concat(stores.Select(s => Saved(s, s.Number("business_id"), "Business", "name", "/shop/business", s.Text("status") == "Active"))) + "</div>") + "</section>";
        content += "<section><h2>Saved products</h2>" + (favorite.Count == 0 ? "<p class='muted'>No saved products yet.</p>" + Link("/shop", "Browse stores") :
            "<div class='saved-list'>" + string.Concat(favorite.Select(p => Saved(p, p.Number("product_id"), "Product", "product_name", "/shop/product", p.Flag("is_orderable")))) + "</div>") + "</section>";
        if (recommended.Count > 0)
            content += "<section><h2>Recommended products</h2><div class='menu'>" + string.Concat(recommended.Select(row =>
                $"<article class='dish'><a href='/shop/product/{row.Number("product_id")}'><span class='dish-text'><h3>{Encode(Name(ctx, row, "product_name"))}</h3>" +
                $"<span class='about'>{Encode(Name(ctx, row, "business_name"))}</span><span class='price'><strong>{EGP(Number(row, "final_price"))}</strong></span></span>{Plate(row)}</a></article>")) + "</div></section>";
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
