using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

public static partial class Shop
{
    // Every store and product row carries the path of its own photo. A listing without one shows an empty plate.
    internal static string Photo(Row row, string css, int width, int height, bool lazy = true) =>
        $"<img class='photo {css}' src='/images/{(row.Text("image") is { Length: > 0 } image ? Encode(image) : "no-photo.svg")}' alt='' " +
        $"width='{width}' height='{height}'{(lazy ? " loading='lazy'" : "")} decoding='async'>";

    internal static string StorePhoto(Row row, string css = "wide", bool lazy = true) => Photo(row, css, 1200, 675, lazy);
    internal static string Plate(Row row, string css = "plate", bool lazy = true) => Photo(row, css, 320, 320, lazy);

    // Stores as customers see them on cards. The WHERE clause and the order are added by each page.
    internal const string StoreCards = """
        SELECT b.business_id, b.name AS business_name, b.name_ar AS business_name_ar, b.image, z.zone_name, z.delivery_fee,
               ISNULL(r.cuisine_type, 'Pharmacy') AS cuisine_type, r.food_category, b.expected_delivery_time, b.opening_hour,
               ratings.avg_rating, ratings.ratings_count, availability.is_open,
               (SELECT MAX(p.discount_amount) FROM dbo.Product p
                WHERE p.business_id = b.business_id AND p.is_available = 1 AND p.stock > 0) AS saving
        FROM dbo.Business b
        JOIN dbo.Zone z ON z.zone_id = b.zone_id
        LEFT JOIN dbo.Restaurant r ON r.business_id = b.business_id
        LEFT JOIN dbo.BusinessRatingsSummary ratings ON ratings.business_id = b.business_id
        CROSS APPLY (SELECT dbo.h_IsBusinessOpen(b.opening_hour, b.closing_hour, CONVERT(time, GETDATE())) AS is_open) availability
        """;

    // zone is the area the customer orders from; null on the public homepage, where every area is shown.
    internal static string StoreCard(HttpContext ctx, Row store, string url, string? zone, bool lazy = true)
    {
        bool open = store.Flag("is_open"), near = zone is null || store.Text("zone_name") == zone;
        var name = Encode(Name(ctx, store, "business_name"));
        var rating = store.Number("ratings_count") == 0 ? "<span class='rating new'>New</span>"
            : $"<span class='rating'><b aria-hidden='true'>★</b> {Number(store, "avg_rating"):0.0} <small>({store.Number("ratings_count")})</small></span>";
        var food = store.Text("food_category") is { Length: > 0 } category && category != store.Text("cuisine_type") ? $"<span>{Encode(category)}</span>" : "";
        return $"""
            <article class='store-card{(open ? "" : " closed")}'>
              <a href='{Encode(url)}'>
                <span class='cover'>{StorePhoto(store, lazy: lazy)}
                  {(open ? "" : $"<span class='closed-sign'>Closed, opens at {Format(store["opening_hour"])}</span>")}
                  {(open && Number(store, "saving") > 0 ? $"<span class='offer'>Save up to {EGP(Number(store, "saving"))}</span>" : "")}</span>
                <span class='store-line'><h3>{name}</h3>{rating}</span>
                <span class='food'><span>{Encode(store.Text("cuisine_type"))}</span>{food}</span>
                <span class='store-facts'>{(near ? $"<span>{store.Number("expected_delivery_time")} min</span><span>Delivery {EGP(Number(store, "delivery_fee"))}</span>"
                    : $"<span class='away'>Outside your delivery area</span><span>{Encode(store.Text("zone_name"))}</span>")}</span>
              </a>
            </article>
            """;
    }

    internal static string Price(Row product)
    {
        var price = $"<strong>{EGP(Number(product, "final_price"))}</strong>";
        return $"<span class='price{(Number(product, "discount_amount") > 0 ? " reduced" : "")}'>" + price +
            (Number(product, "discount_amount") > 0 ? $" <s>{EGP(Number(product, "price"))}</s>" : "") + "</span>";
    }

    // The way to the cart stays in view while choosing dishes, with the number of items and their total.
    private static async Task<string> CartBar(HttpContext ctx, Database db)
    {
        int count = Profile(ctx).Number("cart_items");
        if (count == 0) return "";
        var total = (await db.QueryAsync("SELECT SUM(line_total) AS total FROM dbo.h_CartItems(dbo.h_MyActiveCart(@id))",
            ctx.RequestAborted, Int("@id", UserId(ctx)))).Single();
        return $"<a class='cart-bar' href='/shop/cart'><span class='count'>{count}</span><span>View cart</span><strong>{EGP(Number(total, "total"))}</strong></a>";
    }

    // Meals first, then what goes with them.
    internal static int MenuOrder(string category) => category switch { "Sides" => 1, "Desserts" => 2, "Drinks" => 3, _ => 0 };

    private static async Task<IResult> Business(HttpContext ctx, Html html, Database db, int id)
    {
        var ct = ctx.RequestAborted;
        var store = (await db.QueryAsync("""
            SELECT d.*, f.customer_id AS saved FROM dbo.h_BusinessDetails(@id) d
            LEFT JOIN dbo.Favorite_Business f ON f.business_id = d.business_id AND f.customer_id = @customer
            WHERE d.status = 'Active'
            """, ct, Int("@id", id), Int("@customer", UserId(ctx)))).SingleOrDefault();
        if (store is null) return Results.NotFound();
        var products = await db.QueryAsync("SELECT * FROM dbo.h_BusinessProducts(@id) ORDER BY category, product_name", ct, Int("@id", id));
        var reviews = await db.QueryAsync("""
            SELECT f.rating, f.headline, f.description, f.feedback_date FROM dbo.Feedback f
            JOIN dbo.SubOrder s ON s.suborder_id = f.suborder_id
            WHERE s.business_id = @id AND s.status = 'Delivered'
            ORDER BY f.feedback_date DESC, f.feedback_id DESC
            """, ct, Int("@id", id));
        var name = Name(ctx, store, "business_name");
        bool open = store.Flag("is_open_now"), near = store.Text("zone_name") == Profile(ctx).Text("active_zone");
        var rating = store.Number("number_of_ratings") == 0 ? "<span class='rating new'>New</span>"
            : $"<a class='rating' href='#reviews'><b aria-hidden='true'>★</b> {Number(store, "avg_rating"):0.0} <small>{reviews.Count} {(reviews.Count == 1 ? "review" : "reviews")}</small></a>";
        var description = Name(ctx, store, "description");
        string content = $"""
            <section class='store-top'>
              <div class='store-cover'>{StorePhoto(store, lazy: false)}{Link("/shop", "← All stores", "back")}</div>
              <div class='store-info'>
                <div class='store-title'><h1>{Encode(name)}</h1>{FavoriteForm(ctx, html, id, "Business", store["saved"] != null, id)}</div>
                <p class='store-about'>{rating}{(description.Length > 0 ? $"<span>{Encode(description)}</span>" : "")}</p>
                <dl class='store-numbers'>
                  <div><dt>Delivery time</dt><dd>{store.Number("expected_delivery_time")} min</dd></div>
                  <div><dt>Delivery fee</dt><dd>{EGP(Number(store, "delivery_fee"))}</dd></div>
                  <div><dt>Area</dt><dd>{Encode(store.Text("zone_name"))}</dd></div>
                  <div class='{(open ? "is-open" : "is-closed")}'><dt>{(open ? "Open now" : "Closed")}</dt><dd>{Encode(Hours(store["opening_hour"], store["closing_hour"]))}</dd></div>
                </dl>
              </div>
            </section>
            """ + Message(ctx, ("favorite", "Favorites updated."), ("added", "Added to your cart."));
        if (Uri.TryCreate(store.Text("link_website"), UriKind.Absolute, out var website) && website.Scheme is "https" or "http")
            content += Link(website!.AbsoluteUri, "Business website", "text-link");
        if (!near) content += $"<div class='store-note'>{Notice("Outside your delivery area.")}{Link("/shop/addresses", "Change address")}</div>";
        else if (!open) content += Notice("This store is closed right now.");

        var sections = products.GroupBy(p => p.Text("category")).OrderBy(g => MenuOrder(g.Key)).ToArray();
        if (sections.Length > 1)
            content += "<nav class='menu-nav' aria-label='Menu sections'>" +
                string.Concat(sections.Select((s, i) => $"<a href='#menu-{i}'>{Encode(s.Key)}</a>")) + "</nav>";
        foreach (var (i, section) in sections.Index())
            content += $"<section class='menu-section' id='menu-{i}'><h2>{Encode(section.Key)}</h2><div class='menu'>" +
                string.Concat(section.Select(p => Dish(ctx, html, p, near && open ? id : null))) + "</div></section>";
        if (products.Count == 0) content += "<p class='empty'>No products available right now.</p>";
        content += "<section class='reviews' id='reviews'><h2>Customer reviews</h2>";
        if (reviews.Count == 0) content += "<p class='muted'>No reviews yet.</p>";
        content += string.Concat(reviews.Select(ReviewCard));
        return html.Page(ctx, name, content + "</section>" + await CartBar(ctx, db));
    }

    internal static string ReviewCard(Row review) =>
        $"<article class='review'><h3>{Encode(review.Text("headline"))}</h3><p>{Encode(review.Text("description"))}</p>" +
        $"<small><span aria-label='{review.Number("rating")} stars'>{new string('★', review.Number("rating"))}</span> <span>{Encode(Format(review["feedback_date"]))}</span></small></article>";

    // One dish on a menu. orderFrom is the store to come back to after a one-tap add; null when ordering is not possible.
    private static string Dish(HttpContext ctx, Html html, Row product, int? orderFrom)
    {
        var title = Name(ctx, product, "product_name");
        int id = product.Number("product_id");
        // One tap adds a single item and keeps the customer on this menu.
        string add = orderFrom is null ? "" : html.Post(ctx, "/shop/cart", Hidden("action", "add") + Hidden("product_id", id) +
            Hidden("quantity", 1) + Hidden("back", $"/shop/business/{orderFrom}"), "+", ariaLabel: $"Add {title} to cart", formClass: "quick-add");
        return $"""
            <article class='dish'>
              <a href='/shop/product/{id}'><span class='dish-text'><h3>{Encode(title)}</h3>
                <span class='about'>{Encode(Name(ctx, product, "description"))}</span>{Price(product)}</span>{Plate(product)}</a>{add}
            </article>
            """;
    }

    private static async Task<IResult> Product(HttpContext ctx, Html html, Database db, int id)
    {
        var product = (await db.QueryAsync("""
            SELECT menu.*, b.business_id, b.business_name, b.business_name_ar, b.zone_name, b.is_open_now, f.customer_id AS saved
            FROM dbo.Product p CROSS APPLY dbo.h_BusinessDetails(p.business_id) b
            CROSS APPLY dbo.h_BusinessProducts(p.business_id) menu
            LEFT JOIN dbo.Favorite_Product f ON f.product_id = p.product_id AND f.customer_id = @customer
            WHERE p.product_id = @id AND menu.product_id = p.product_id
            """, ctx.RequestAborted, Int("@id", id), Int("@customer", UserId(ctx)))).SingleOrDefault();
        if (product is null) return Results.NotFound();
        int business = product.Number("business_id");
        var name = Name(ctx, product, "product_name");
        var content = Link($"/shop/business/{business}", "← " + Name(ctx, product, "business_name"), "back") +
            Message(ctx, ("favorite", "Favorites updated.")) +
            $"<section class='product'>{Plate(product, "plate large", lazy: false)}<div class='product-info'>" +
            $"<div class='store-title'><h1>{Encode(name)}</h1>{FavoriteForm(ctx, html, id, "Product", product["saved"] != null, business)}</div>" +
            $"<p>{Encode(Name(ctx, product, "description"))}</p>{Price(product)}";
        if (product.Number("stock") <= 5) content += $"<p class='status'>Only {product.Number("stock")} left</p>";
        if (product.Text("zone_name") != Profile(ctx).Text("active_zone"))
            content += Notice("Outside your delivery area.") + Link("/shop/addresses", "Change address");
        else if (!product.Flag("is_open_now")) content += Notice("This store is closed right now.");
        else content += html.Post(ctx, "/shop/cart", Hidden("action", "add") + Hidden("product_id", id) +
            Input("Quantity", "quantity", type: "number", extra: $"min='1' max='{Math.Min(10, product.Number("stock"))}' value='1'") +
            Input("Note for the store (optional)", "notes", 255, required: false), "Add to cart", formClass: "add-form");
        return html.Page(ctx, name, content + "</div></section>");
    }
}
