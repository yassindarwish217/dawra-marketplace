using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

// The store page of a partner: the cover photo, texts, opening hours and phones, or the application for a new store.
internal static class PartnerStore
{
    private const string Path = "/partner/store";

    public static void Map(WebApplication app)
    {
        var routes = app.MapGroup(Path).RequireAuthorization(p => p.RequireRole("Partner"));
        routes.MapGet("", Store);
        routes.MapPost("", Save);
    }

    private static async Task<Row?> Business(HttpContext c, Database db) =>
        (await db.QueryAsync("SELECT * FROM dbo.h_MyBusiness(@id)", c.RequestAborted, Int("@id", UserId(c)))).SingleOrDefault();

    private static string Hour(string label, string name, object? value) => Input(label, name, type: "time", extra: Value(Format(value)));

    private static string Phone(bool required, string typed = "") => Input("Phone (11 digits)", "phone", 11, "tel", required, "pattern='[0-9]{11}' inputmode='numeric' " + Value(typed));

    private static Task<IResult> Store(HttpContext c, Html html, Database db) => Page(c, html, db);

    private static async Task<IResult> Page(HttpContext c, Html html, Database db, string? error = null)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        var ct = c.RequestAborted;
        var business = await Business(c, db);
        var message = Message(c, ("registered", "Your store was sent for approval."), ("saved", "Changes saved."), ("phone-removed", "Phone number removed."), ("phone-added", "Phone number added.")) + Notice(error);
        if (business is null || business.Text("status") == "Rejected")
            return html.Page(c, "Register a store", Heading("Register your store", "Fill this in once. An admin checks it, then customers in your area can order.") + message +
                (business is null ? "" : Notice("Your application was rejected. You can apply again.")) + await ApplicationAsync(c, html, db), error is null ? 200 : 400);

        var phones = await db.QueryAsync("SELECT * FROM dbo.h_BusinessPhones(@id)", ct, Int("@id", business.Number("business_id")));
        var state = business.Text("status") switch { "Active" => ("good", "Active"), "Pending" => ("live", "Waiting for approval"), var other => ("bad", other) };
        var fields = Hidden("action", "profile") + $"<div class='editor-cover'>{Photos.Picker(Shop.StorePhoto(business, lazy: false), "broad", 1200, 675)}</div>" +
            "<div class='editor-fields'><div class='pair'>" +
            $"<div class='fixed'><span>Name</span><strong>{Encode(business.Text("business_name"))}</strong></div>" +
            Input("Name in Arabic", "name_ar", 100, required: false, extra: "dir='rtl' lang='ar' " + Value(business.Text("business_name_ar"))) +
            PartnerMenu.Area("Description in English", "description", business.Text("description"), "dir='ltr' lang='en'") +
            PartnerMenu.Area("Description in Arabic", "description_ar", business.Text("description_ar"), "dir='rtl' lang='ar'") +
            Hour("Opens at", "opening", business["opening_hour"]) + Hour("Closes at", "closing", business["closing_hour"]) +
            Input("Website", "website", 255, "url", false, "dir='ltr' placeholder='https://' " + Value(business.Text("link_website"))) + "</div>" +
            "<p class='muted'>Use the same opening and closing time to stay open 24 hours.</p></div>";
        var content = $"<div class='page-bar'><h1>Store</h1><span class='status {state.Item1}'>{Encode(state.Item2)}</span></div>" + message + Notice(business.Text("suspension_reason")) +
            "<div class='store-editor'>" + html.Post(c, Path, fields, "Save store", formClass: "editor") + "<aside>" +
            "<section class='phones'><h2>Phones</h2>" + (phones.Count == 0 ? "<p class='muted'>No phone numbers yet.</p>" : "<ul>" + string.Concat(phones.Select(p =>
                $"<li><strong dir='ltr'>{Encode(p.Text("phone"))}</strong>" + (phones.Count == 1 ? "" : html.Post(c, Path, Hidden("action", "remove-phone") + Hidden("phone", p.Text("phone")), "Remove",
                    $"Remove {p.Text("phone")} from this business?", $"Remove phone {p.Text("phone")}", "quiet")) + "</li>")) + "</ul>") +
            html.Post(c, Path, Hidden("action", "add-phone") + Phone(true), "Add phone", formClass: "phone-form") + "</section>" +
            "<section><h2>Delivery</h2><dl class='store-numbers'>" +
            $"<div><dt>Area</dt><dd>{Encode(business.Text("zone_name"))}</dd></div><div><dt>Delivery time</dt><dd>{business.Number("expected_delivery_time")} min</dd></div>" +
            $"<div><dt>Type</dt><dd>{Encode(business.Text("cuisine_type") is { Length: > 0 } cuisine ? cuisine : business.Text("pharmacy_type"))}</dd></div></dl></section></aside></div>";
        return html.Page(c, "Store", content);
    }

    private static async Task<string> ApplicationAsync(HttpContext c, Html html, Database db)
    {
        var zones = await db.QueryAsync("SELECT * FROM dbo.h_ZoneList ORDER BY zone_name", c.RequestAborted);
        bool pharmacy = Kept(c, "type") == "Pharmacy";
        string Typed(string key, string start = "") => Value(Kept(c, key, start));
        string Kind(string value, string label, bool chosen) => $"<label><input type='radio' name='type' value='{value}' required{(chosen ? " checked" : "")}><span>{label}</span></label>";
        return html.Post(c, Path, Hidden("action", "register") +
            "<fieldset class='choices two'><legend>What do you sell?</legend>" + Kind("Restaurant", "Food", !pharmacy) + Kind("Pharmacy", "Pharmacy products", pharmacy) + "</fieldset><div class='pair'>" +
            Input("Store name", "name", 100, extra: Typed("name")) + Select("Area", "zone", Options(zones, "zone_id", "zone_name"), Kept(c, "zone")) +
            $"<div class='for-food'>{Input("Cuisine, such as Egyptian", "cuisine", 50, required: false, extra: Typed("cuisine"))}</div><div class='for-food'>{Input("Main food, such as Grills", "food", 50, required: false, extra: Typed("food"))}</div>" +
            $"<div class='for-pharmacy'>{Input("Pharmacy type, such as Community", "pharmacy", 50, required: false, extra: Typed("pharmacy"))}</div>" +
            Input("Opens at", "opening", type: "time", extra: Typed("opening")) + Input("Closes at", "closing", type: "time", extra: Typed("closing")) +
            Input("Minutes to deliver an order", "minutes", type: "number", extra: "min='1' max='240' " + Typed("minutes", "30")) + Phone(false, Kept(c, "phone")) +
            Input("Website (optional)", "website", 255, "url", false, "dir='ltr' placeholder='https://' " + Typed("website")) + "</div>" +
            PartnerMenu.Area("Description (optional)", "description", Kept(c, "description"), "dir='auto'"), "Send for approval", formClass: "editor application");
    }

    private static async Task<IResult> Save(HttpContext c, Database db, Html html)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        var ct = c.RequestAborted;
        var f = await c.Request.ReadFormAsync(ct);
        var action = f.Field("action");
        if (action == "register")
            return await Register(c, db, f) is var registered and not 0 ? await Page(c, html, db, Messages.For("registered", registered)) : Done(Path, 0, "registered");
        if (await Business(c, db) is not { } business) return Done(Path, -3, "saved", "profile");
        int id = business.Number("business_id");
        var phone = f.Field("phone");
        bool validPhone = phone.Length == 11 && phone.All(char.IsAsciiDigit);
        if (action == "add-phone")
            return Done(Path, validPhone ? await db.ExecuteAsync("dbo.Add_Business_Phone", ct, Int("@business_id", id), Text("@phone", phone, 11, true)) : -1, "phone-added", "add-phone");
        if (action == "remove-phone")
            return Done(Path, validPhone ? await db.ExecuteAsync("dbo.Remove_Business_Phone", ct, Int("@business_id", id), Text("@phone", phone, 11, true)) : -1, "phone-removed", "phone");
        if (action != "profile" || !Hours(f, out var open, out var close) || !Website(f) ||
            !f.Size("name_ar", 100, true) || !f.Size("description", 255, true) || !f.Size("description_ar", 255, true)) return Done(Path, -1, "saved", "profile");
        int code = await db.ExecuteAsync("dbo.Update_Business_Info", ct, Int("@business_id", id), Time("@opening_hour", open), Time("@closing_hour", close),
            Text("@phone", null, 11, true), Text("@link_website", f.Field("website"), 255), Flag("@texts", true), Text("@description", f.Field("description"), 255),
            Text("@name_ar", f.Field("name_ar"), 100), Text("@description_ar", f.Field("description_ar"), 255));
        if (code != 0) return Done(Path, code, "saved", "profile");
        return Done(Path, await Photos.SaveAsync(c, db, f.Files["photo"], null), "saved", "photo");
    }

    private static bool Hours(IFormCollection f, out TimeOnly open, out TimeOnly close)
    {
        close = default;
        return TimeOnly.TryParseExact(f.Field("opening"), "HH:mm", out open) && TimeOnly.TryParseExact(f.Field("closing"), "HH:mm", out close);
    }

    private static bool Website(IFormCollection f) => f.Field("website") is var site &&
        (site.Length == 0 || site.Length <= 255 && Uri.TryCreate(site, UriKind.Absolute, out var url) && url.Scheme is "http" or "https");

    private static async Task<int> Register(HttpContext c, Database db, IFormCollection f)
    {
        string type = f.Field("type"), phone = f.Field("phone");
        bool food = type == "Restaurant";
        if (!f.Size("name", 100) || !f.Size("description", 255, true) || !Positive(f.Field("zone"), out var zone) || !Positive(f.Field("minutes"), out var minutes) ||
            !Hours(f, out var open, out var close) || !Website(f) || phone.Length != 0 && (phone.Length != 11 || !phone.All(char.IsAsciiDigit)) ||
            type is not ("Restaurant" or "Pharmacy") || (food ? !f.Size("cuisine", 50) || !f.Size("food", 50) : !f.Size("pharmacy", 50)))
            return -1;
        return await db.ExecuteAsync("dbo.Register_Business", c.RequestAborted,
            Int("@partner_id", UserId(c)), Text("@name", f.Field("name"), 100), Text("@description", f.Field("description"), 255),
            Text("@link_website", f.Field("website"), 255), Int("@zone_id", zone), Time("@opening_hour", open), Time("@closing_hour", close),
            Int("@expected_delivery_time", minutes), Text("@phone", phone, 11, true), Text("@business_type", type, 20),
            Text("@cuisine_type", food ? f.Field("cuisine") : null, 50), Text("@food_category", food ? f.Field("food") : null, 50),
            Text("@pharmacy_type", food ? null : f.Field("pharmacy"), 50));
    }
}
