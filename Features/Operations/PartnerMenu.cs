using System.Globalization;
using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

// The menu as the partner keeps it: the same plates customers see, with the stock and an on/off switch beside each one.
internal static class PartnerMenu
{
    private const string Path = "/partner/manage";

    public static void Map(WebApplication app)
    {
        var routes = app.MapGroup(Path).RequireAuthorization(p => p.RequireRole("Partner"));
        routes.MapGet("", Menu);
        routes.MapGet("/new", (HttpContext c, Html html, Database db) => Editor(c, html, db, null));
        routes.MapGet("/{id:int}", (HttpContext c, Html html, Database db, int id) => Editor(c, html, db, id));
        routes.MapPost("", Save);
    }

    private static Task<List<Row>> Products(HttpContext c, Database db) =>
        db.QueryAsync("SELECT * FROM dbo.h_MyProducts(@id) ORDER BY category, product_name", c.RequestAborted, Int("@id", UserId(c)));

    private static async Task<Row?> Business(HttpContext c, Database db) =>
        (await db.QueryAsync("SELECT * FROM dbo.h_MyBusiness(@id)", c.RequestAborted, Int("@id", UserId(c)))).SingleOrDefault();

    private static async Task<IResult> Menu(HttpContext c, Html html, Database db)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        if (await Business(c, db) is not { } business || business.Text("status") == "Rejected") return Results.Redirect("/partner/store");
        var products = await Products(c, db);
        var sections = products.GroupBy(p => p.Text("category")).OrderBy(g => Shop.MenuOrder(g.Key)).ToArray();
        var content = "<div class='page-bar'><div><h1>Menu</h1>" +
            $"<p class='muted'>{products.Count} {(products.Count == 1 ? "product" : "products")}</p></div>" +
            $"<a class='button big' href='{Path}/new'>{Icon("plus")}<span>Add a product</span></a></div>" + Notice(business.Text("suspension_reason")) +
            "<div class='toast'>" + Message(c, ("saved", "Changes saved.")) + "</div>";
        if (products.Count == 0)
            return html.Page(c, "Menu", content + $"<div class='waiting'>{Shop.Plate([], "plate large", lazy: false)}<strong>Your menu is empty</strong><p>Add your first product with a photo, and customers can order it straight away.</p></div>");
        if (sections.Length > 1)
            content += "<nav class='menu-nav' aria-label='Menu sections'>" + string.Concat(sections.Select((s, i) => $"<a href='#menu-{i}'>{Encode(s.Key)}</a>")) + "</nav>";
        foreach (var (i, section) in sections.Index())
            content += $"<section class='menu-section' id='menu-{i}'><h2>{Encode(section.Key)}</h2><div class='menu'>" + string.Concat(section.Select(p => Item(c, html, p))) + "</div></section>";
        return html.Page(c, "Menu", content);
    }

    private static string Item(HttpContext c, Html html, Row product)
    {
        var name = Name(c, product, "product_name");
        var other = name == product.Text("product_name") ? product.Text("product_name_ar") : product.Text("product_name");
        return $"""
            <article class='item{(product.Flag("is_available") ? "" : " paused")}'>
              <a href='{Path}/{product.Number("product_id")}'>{Shop.Plate(product, "plate")}<span class='dish-text'><h3>{Encode(name)}</h3>
                {(other.Length > 0 ? $"<span class='about'><bdi>{Encode(other)}</bdi></span>" : "")}{Shop.Price(product)}<span class='edit'>Edit</span></span></a>
              {Controls(c, html, product, Path)}
            </article>
            """;
    }

    // Units in stock and the on/off switch: the two things a kitchen changes during the day.
    private static string Controls(HttpContext c, Html html, Row product, string back)
    {
        int stock = product.Number("stock");
        bool on = product.Flag("is_available");
        var id = Hidden("product", product.Number("product_id")) + Hidden("back", back);
        var name = Name(c, product, "product_name");
        return "<div class='controls'>" +
            html.Post(c, Path, Hidden("action", "inventory") + id + Hidden("expected", stock) +
                $"<label class='{(stock == 0 ? "none" : stock <= 5 ? "few" : "")}'><span>{(stock == 0 ? "Sold out" : "In stock")}</span>" +
                $"<input name='units' type='number' inputmode='numeric' required min='0' max='2147483647' value='{stock}'></label>", "Save", formClass: "stock", ariaLabel: $"Save stock of {name}") +
            html.Post(c, Path, Hidden("action", "availability") + id + Hidden("available", on ? "0" : "1"), on ? "On the menu" : "Paused", formClass: "switch", on: on) + "</div>";
    }

    private static async Task<IResult> Editor(HttpContext c, Html html, Database db, int? id, string? error = null)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        if (await Business(c, db) is not { } business || business.Text("status") == "Rejected") return Results.Redirect("/partner/store");
        var products = await Products(c, db);
        var product = products.SingleOrDefault(p => p.Number("product_id") == id);
        if (id is not null && product is null) return Results.NotFound();
        string title = product is null ? "Add a product" : Name(c, product, "product_name");
        string Money(string key) => product is null ? "" : Number(product, key).ToString("0.##", CultureInfo.InvariantCulture);
        var fields = Hidden("action", "product") + (id is null ? "" : Hidden("product", id)) +
            $"<div class='editor-photo'>{Photos.Picker(Shop.Plate(product ?? [], "plate large", lazy: false), "round", 800, 800)}<p class='muted'>A square photo from above looks best.</p></div>" +
            "<div class='editor-fields'><div class='pair'>" +
            Input("Name in English", "name", 100, extra: "dir='ltr' lang='en' " + Value(Kept(c, "name", product?.Text("product_name")))) +
            Input("Name in Arabic", "name_ar", 100, required: false, extra: "dir='rtl' lang='ar' " + Value(Kept(c, "name_ar", product?.Text("product_name_ar")))) +
            Area("Description in English", "description", Kept(c, "description", product?.Text("description")), "dir='ltr' lang='en'") +
            Area("Description in Arabic", "description_ar", Kept(c, "description_ar", product?.Text("description_ar")), "dir='rtl' lang='ar'") +
            Input("Menu section", "category", 50, extra: "list='sections' autocomplete='off' " + Value(Kept(c, "category", product is null ? "" : Localizer.Text(c, product.Text("category"))))) +
            $"<datalist id='sections'>{string.Concat(products.Select(p => Localizer.Text(c, p.Text("category"))).Distinct().Select(s => $"<option value='{Encode(s)}'></option>"))}</datalist>" +
            (id is null ? Input("Units in stock", "units", type: "number", extra: "min='0' max='100000' " + Value(Kept(c, "units", "10"))) : "") +
            Input("Price (EGP)", "price", type: "number", extra: "min='0.01' step='0.01' " + Value(Kept(c, "price", Money("price")))) +
            Input("Discount (EGP), up to half the price", "discount", type: "number", required: false, extra: "min='0' step='0.01' " + Value(Kept(c, "discount", Money("discount_amount")))) + "</div></div>";
        var content = Link(Path, "← Menu", "back") + $"<div class='page-bar'><h1>{Encode(title)}</h1>{(product is null ? "" : Controls(c, html, product, $"{Path}/{id}"))}</div>" +
            Message(c, ("saved", "Changes saved.")) + Notice(error) +
            Notice(error is not null && c.Request.Form.Files.Any(file => file.Length > 0) ? "Choose your photo again, it was not saved." : null) +
            html.Post(c, Path, fields, id is null ? "Add to the menu" : "Save product", formClass: "editor");
        return html.Page(c, title, content, error is null ? 200 : 400);
    }

    internal static string Area(string label, string name, string? value, string extra = "") =>
        $"<label>{Encode(label)}<textarea name='{name}' maxlength='255' rows='3' {extra}>{Encode(value)}</textarea></label>";

    private static async Task<IResult> Save(HttpContext c, Database db, Html html)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        var ct = c.RequestAborted;
        var f = await c.Request.ReadFormAsync(ct);
        if (await Business(c, db) is not { } business) return Done(Path, -3, "saved", "profile");
        int? id = null;
        Row? product = null;
        if (f.Field("product").Length > 0)
        {
            if (!Positive(f.Field("product"), out var number)) return Done(Path, -1, "saved", "product");
            product = (await Products(c, db)).SingleOrDefault(p => p.Number("product_id") == number);
            if (product is null) return Done(Path, -3, "saved", "product");
            id = number;
        }
        // Stock and the switch return to the page they were used on.
        var back = f.Field("back") == $"{Path}/{id}" ? f.Field("back") : Path;
        switch (f.Field("action"))
        {
            case "inventory":
                if (id is null || !int.TryParse(f.Field("units"), out int units) || units < 0 || !int.TryParse(f.Field("expected"), out int expected))
                    return Done(back, -1, "saved", "inventory");
                return Done(back, await db.ExecuteAsync("dbo.Set_Inventory", ct, Int("@partner_id", UserId(c)),
                    Int("@product_id", id.Value), Int("@expected", expected), Int("@units", units)), "saved", "inventory");
            case "availability" when id is not null && f.Field("available") is "0" or "1":
                return Done(back, await db.ExecuteAsync("dbo.Toggle_Product_Status", ct, Id("@product_id", id), Flag("@is_available", f.Field("available") == "1")),
                    "saved", "availability-product");
            case "product":
                break;
            default:
                return Done(Path, -1, "saved", "product");
        }

        // A mistake brings the form back with everything that was typed.
        Task<IResult> Again(string about, int code = -1) => Editor(c, html, db, id, Messages.For(about, code));
        // An empty box means no units yet; anything else must be a whole number.
        int stock = 0;
        if (id is null && f.Field("units").Length > 0 && !(int.TryParse(f.Field("units"), out stock) && stock >= 0)) return await Again("inventory");
        decimal discount = 0;
        if (f.Field("discount").Length > 0 && !Amount(f.Field("discount"), out discount)) return await Again("discount");
        if (!f.Size("name", 100) || !f.Size("description", 255, true) || !f.Size("name_ar", 100, true) || !f.Size("description_ar", 255, true) ||
            !f.Size("category", 50) || !Amount(f.Field("price"), out var price) || price <= 0) return await Again("product");
        if (discount > price / 2) return await Again("discount");
        var section = Localizer.English(f.Field("category"), (await Products(c, db)).Select(p => p.Text("category")));
        int code = await db.ExecuteAsync("dbo.Upsert_Product", ct, Int("@business_id", business.Number("business_id")), Id("@product_id", id),
            Text("@name", f.Field("name"), 100), Text("@description", f.Field("description"), 255), Text("@category", section, 50),
            Money("@price", price), Money("@discount", discount), Flag("@is_available", product?.Flag("is_available") ?? true),
            Id("@stock", id is null ? stock : null), Flag("@arabic", true), Text("@name_ar", f.Field("name_ar"), 100), Text("@description_ar", f.Field("description_ar"), 255));
        if (code != 0) return await Again("product", code);
        id ??= (await Products(c, db)).Max(p => p.Number("product_id"));
        // The product is saved by now, so a photo that cannot be used is reported on the product's own page.
        code = await Photos.SaveAsync(c, db, f.Files["photo"], id);
        return code == 0 ? Done(Path, 0) : Done($"{Path}/{id}", code, "saved", "photo");
    }
}
