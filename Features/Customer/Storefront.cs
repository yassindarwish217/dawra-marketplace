using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

public static partial class Shop
{
    // Food photography is bundled in a four-column sheet. Unknown listings use the courier artwork.
    private static string Photo(int tile) => tile < 0
        ? "<span class='photo fallback' aria-hidden='true'></span>"
        : $"<span class='photo tile-{tile}' aria-hidden='true'></span>";

    private static string StoreImage(string name) => Photo(name switch
    {
        "Nile Kitchen" => 0, "Cairo Grill" => 1, "Basil Pharmacy" or "Gezira Care Pharmacy" => 2,
        "Palm Table" => 3, "Garden Bites" => 4, _ => -1
    });

    private static string ProductImage(string name) => Photo(name switch
    {
        "Koshary Large" or "Koshary Small" => 0, "Margherita Pizza" => 1, "Salmon Roll" => 3,
        "Mixed Grill" => 4, "Rice Pudding" => 5, "Pepperoni Pizza" => 6, "Tiramisu" => 7,
        "Panadol Extra" or "Aspirin" => 8, "Vitamin C" => 9, "Hand Sanitizer" => 10, "Face Mask" => 11,
        "Miso Soup" => 12, "Green Tea Ice Cream" => 13, "Kofta Sandwich" => 14, "Hawawshi" => 15,
        _ => -1
    });

    private static string Price(Row product)
    {
        var price = $"<strong>{EGP(Number(product, "final_price"))}</strong>";
        return Number(product, "discount_amount") > 0
            ? $"{price} <s>{EGP(Number(product, "price"))}</s>" : price;
    }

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
        var name = store.Text("business_name");
        var rating = store.Number("number_of_ratings") == 0 ? "New" : $"★ {Number(store, "avg_rating"):0.0}";
        string content = Link("/shop", "← All stores", "text-link") + Message(ctx, ("favorite", "Favorites updated."),
            ("added", "Added to your cart.")) + $"""
            <section class='feature'>
              {StoreImage(name)}
              <div>
                <p class='eyebrow'>{Encode(store.Text("zone_name"))} · {store.Number("expected_delivery_time")} min</p>
                <h1>{Encode(name)}</h1>
                <p><strong>{rating}</strong> · <a href='#reviews'>{reviews.Count} {(reviews.Count == 1 ? "review" : "reviews")}</a></p>
                <p>{(Equals(store["opening_hour"], store["closing_hour"]) ? "" : store.Flag("is_open_now") ? "Open now · " : "Closed · ")}{Encode(Hours(store["opening_hour"], store["closing_hour"]))}</p>
                {FavoriteForm(ctx, html, id, "Business", store["saved"] != null, id)}
              </div>
            </section>
            """;
        if (store.Text("description") is { Length: > 0 } description)
            content += $"<p>{Encode(description)}</p>";
        if (Uri.TryCreate(store.Text("link_website"), UriKind.Absolute, out var website) && website.Scheme is "https" or "http")
            content += Link(website.AbsoluteUri, "Business website");
        if (store.Text("zone_name") != Profile(ctx).Text("active_zone"))
            content += Notice("Outside your delivery area.") + Link("/shop/addresses", "Change address");
        bool canOrder = store.Text("zone_name") == Profile(ctx).Text("active_zone") && store.Flag("is_open_now");
        content += "<h2>Available products</h2><div class='menu'>";
        foreach (var product in products)
        {
            string title = product.Text("product_name");
            int productId = product.Number("product_id");
            // One tap adds a single item and keeps the customer on this menu.
            string quickAdd = canOrder ? html.Post(ctx, "/shop/cart", Hidden("action", "add") + Hidden("product_id", productId) +
                Hidden("quantity", 1) + Hidden("back", $"/shop/business/{id}"), "+", ariaLabel: $"Add {title} to cart", formClass: "quick-add") : "";
            content += $"""
                <article class='dish'>
                    <a class='dish-link' href='/shop/product/{productId}'>
                    {ProductImage(title)}
                    <div><small>{Encode(product.Text("category"))}</small><h3>{Encode(title)}</h3>
                    {Price(product)}</div>
                    </a>{quickAdd}
                </article>
                """;
        }
        if (products.Count == 0) content += "<p>No products available right now.</p>";
        content += "</div><h2 id='reviews'>Customer reviews</h2>";
        if (reviews.Count == 0) content += "<p>No reviews yet.</p>";
        foreach (var review in reviews)
            content += $"<article class='panel'><small>★ {review.Number("rating")} / 5 · {Encode(Format(review["feedback_date"]))}</small>" +
                $"<h3>{Encode(review.Text("headline"))}</h3><p>{Encode(review.Text("description"))}</p></article>";
        return html.Page(ctx, name, content);
    }

    private static async Task<IResult> Product(HttpContext ctx, Html html, Database db, int id)
    {
        var product = (await db.QueryAsync("""
            SELECT menu.*, b.business_id, b.business_name, b.zone_name, b.is_open_now, f.customer_id AS saved
            FROM dbo.Product p CROSS APPLY dbo.h_BusinessDetails(p.business_id) b
            CROSS APPLY dbo.h_BusinessProducts(p.business_id) menu
            LEFT JOIN dbo.Favorite_Product f ON f.product_id = p.product_id AND f.customer_id = @customer
            WHERE p.product_id = @id AND menu.product_id = p.product_id
            """, ctx.RequestAborted, Int("@id", id), Int("@customer", UserId(ctx)))).SingleOrDefault();
        if (product is null) return Results.NotFound();
        int business = product.Number("business_id");
        var name = product.Text("product_name");
        var content = Link($"/shop/business/{business}", "← " + product.Text("business_name"), "text-link") +
            Message(ctx, ("favorite", "Favorites updated.")) +
            $"<section class='feature product'>{ProductImage(name)}<div><p class='eyebrow'>{Encode(product.Text("category"))}</p>" +
            $"<h1>{Encode(name)}</h1><p>{Encode(product.Text("description"))}</p><p>{Price(product)}</p>";
        if (product.Number("stock") <= 5) content += $"<p class='status'>Only {product.Number("stock")} left</p>";
        if (product.Text("zone_name") != Profile(ctx).Text("active_zone"))
            content += Notice("Outside your delivery area.") + Link("/shop/addresses", "Change address");
        else if (!product.Flag("is_open_now")) content += Notice("This store is closed right now.");
        else content += html.Post(ctx, "/shop/cart", Hidden("action", "add") + Hidden("product_id", id) +
            Input("Quantity", "quantity", type: "number", extra: $"min='1' max='{Math.Min(10, product.Number("stock"))}' value='1'") +
            Input("Note for the store (optional)", "notes", 255, required: false), "Add to cart");
        content += FavoriteForm(ctx, html, id, "Product", product["saved"] != null, business);
        return html.Page(ctx, name, content + "</div></section>");
    }
}
