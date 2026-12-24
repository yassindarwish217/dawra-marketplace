using System.Globalization;
using System.Net.Mail;
using Microsoft.AspNetCore.Authentication;
using static Marketplace.Html;

namespace Marketplace;

public static class Accounts
{
    // Only same-site paths are followed after login, so a link cannot send someone to another site.
    public static string? LocalReturn(string? path) =>
        !string.IsNullOrEmpty(path) && path.Length <= 512 && path[0] == '/' &&
        (path.Length == 1 || (path[1] != '/' && path[1] != '\\')) && !path.Any(char.IsControl) ? path : null;

    public static string Clean(string value) =>
        new string(value.Where(c => c is not ('\u200B' or '\u200C' or '\u200D' or '\u200E' or '\u200F' or '\u061C' or '\uFEFF')
            && c is not (>= '\u202A' and <= '\u202E') && c is not (>= '\u2066' and <= '\u2069')).ToArray()).Trim();

    private static string ReturnQuery(string? path) =>
        LocalReturn(path) is { } local ? "?returnUrl=" + Uri.EscapeDataString(local) : "";

    private static string? Role(string input) => Roles.FirstOrDefault(role => role.Equals(input, StringComparison.OrdinalIgnoreCase));

    public static void Map(WebApplication app)
    {
        app.MapGet("/", Landing);
        app.MapGet("/login/{role}", (HttpContext context, Html html, string role, bool? registered, string? returnUrl) =>
            Role(role) is { } selected ? Login(context, html, selected, registered: registered == true, returnUrl: returnUrl) : Results.NotFound());
        app.MapPost("/login/{role}", SignIn).RequireRateLimiting("account");
        app.MapGet("/register/{role}", (HttpContext context, Html html, Database database, string role) =>
            RegisterPage(context, html, database, role));
        app.MapPost("/register/{role}", Register).RequireRateLimiting("account");
        app.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync();
            return Results.Redirect("/");
        }).RequireAuthorization();
    }

    private static async Task<IResult> Landing(HttpContext context, Html html, Database db)
    {
        if (context.User.Identity?.IsAuthenticated == true) return Results.Redirect(context.User.IsInRole("Customer") ? "/shop" : "/home");

        var descriptions = new Dictionary<string, string>
        {
            ["Customer"] = "Order food and pharmacy items to your door.",
            ["Partner"] = "Sell your menu and follow your kitchen.",
            ["Rider"] = "Deliver nearby and see your earnings.",
            ["Admin"] = "Run the areas, stores and reports."
        };
        var back = ReturnQuery(context.Request.Query["ReturnUrl"]);
        var cards = string.Concat(Roles.Select(role =>
        {
            var slug = role.ToLowerInvariant();
            return $"<article class='role-card' aria-labelledby='{slug}-title'><h3 id='{slug}-title'>{role}</h3>" +
                $"<p>{descriptions[role]}</p><div class='actions'>" + Link($"/login/{slug}{back}", "Log in") +
                (role == "Admin" ? "" : Link($"/register/{slug}", "Register", "text-link")) + "</div></article>";
        }));
        string[] plates = ["koshary", "margherita-pizza", "salmon-roll", "mixed-grill", "rice-pudding"];
        return html.Page(context, "Local delivery marketplace", $"""
            <section class='hero' aria-labelledby='hero-title'>
              <div class='hero-copy'>
                <h1 id='hero-title'>Your neighborhood, delivered.</h1>
                <p>From hot koshary to pharmacy essentials, get what you need from stores around the corner.</p>
                <div class='actions'>
                  <a class='button big' href='/login/customer{back}'>Start shopping</a>
                  <a class='text-link' href='/register/customer'>Create an account</a>
                </div>
              </div>
              <div class='hero-table'>
                <img class='hero-courier' src='/images/courier.jpg' width='1200' height='800' fetchpriority='high' alt='A Dawra courier rides through Cairo.'>
                {string.Concat(plates.Select((plate, i) => $"<img class='hero-plate p{i + 1}' src='/images/food/{plate}.jpg' width='320' height='320' alt=''>"))}
              </div>
            </section>
            """ + await PublicStores(context, db) + $"""
            <section class='roles' id='roles' aria-labelledby='roles-title'>
              <h2 id='roles-title'>Your place in Dawra</h2>
              <div class='role-list'>{cards}</div>
            </section>
            """);
    }

    // Two restaurants from every area, open ones first. The homepage also works while the database is away.
    private static async Task<string> PublicStores(HttpContext context, Database db)
    {
        if (!db.IsConfigured) return "";
        try
        {
            var stores = await db.QueryAsync($"""
                SELECT TOP 8 * FROM (
                    SELECT cards.*, ROW_NUMBER() OVER (PARTITION BY cards.zone_name ORDER BY cards.is_open DESC, cards.ratings_count DESC, cards.business_id) AS place
                    FROM ({Shop.StoreCards}
                        WHERE b.status = 'Active' AND r.business_id IS NOT NULL) cards) ranked
                WHERE place <= 2 ORDER BY is_open DESC, place, zone_name
                """, context.RequestAborted);
            if (stores.Count == 0) return "";
            return "<section aria-labelledby='stores-title'><h2 id='stores-title'>Restaurants on Dawra</h2><div class='stores front'>" +
                string.Concat(stores.Select(store => Shop.StoreCard(context, store,
                    "/login/customer?returnUrl=" + Uri.EscapeDataString($"/shop/business/{store.Number("business_id")}"), null))) + "</div></section>";
        }
        catch (Microsoft.Data.SqlClient.SqlException)
        {
            return "";
        }
    }

    private static IResult Login(HttpContext context, Html html, string role, string? error = null, bool registered = false, int status = 200, string? returnUrl = null)
    {
        if (context.User.Identity?.IsAuthenticated == true) return Results.Redirect("/home");
        var back = LocalReturn(returnUrl) is { } local ? $"<input type='hidden' name='returnUrl' value='{Encode(local)}'>" : "";
        var fields = back + Input("Username", "username", 30, extra: "autocomplete='username' dir='ltr' autocapitalize='none' spellcheck='false'") +
            Input("Password", "password", AccountAccess.PasswordLimit, "password", extra: "autocomplete='current-password' dir='ltr'");
        var form = html.Post(context, $"/login/{role}", fields, "Log in");
        var register = role == "Admin" ? "" : Link($"/register/{role}", "Create an account");
        return html.Page(context, $"{role} login", "<section class='auth'>" +
            Heading(role == "Customer" ? "Log in" : $"{role} login", "Enter your username and password.") + Notice(error) +
            Notice(registered ? "Account created. You can log in now." : null, true) +
            form + $"<div class='actions'>{register}{Link("/#roles", "Change role")}</div></section>", status);
    }

    private static async Task<IResult> SignIn(HttpContext context, Html html, Database database, AccountAccess access, string role)
    {
        if (Role(role) is not { } selected) return Results.NotFound();
        if (context.User.Identity?.IsAuthenticated == true) return Results.Redirect("/home");
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        // Text copied from a right-to-left page can carry invisible direction marks and spaces; remove them.
        var username = Clean(form["username"].ToString());
        var typed = form["password"].ToString();
        var password = typed;
        var returnUrl = LocalReturn(form["returnUrl"]);
        if (username.Length is < 1 or > 30 || password.Length is < 1 or > AccountAccess.PasswordLimit)
            return Login(context, html, selected, "Enter your username and password.", status: 400, returnUrl: returnUrl);
        if (!database.IsConfigured) return Login(context, html, selected, "The database connection has not been configured.", status: 503, returnUrl: returnUrl);
        var principal = await access.AuthenticateAsync(username, password, selected, context.RequestAborted);
        if (principal is null && Clean(typed) is { Length: > 0 } cleaned && cleaned != typed)
            principal = await access.AuthenticateAsync(username, cleaned, selected, context.RequestAborted);
        if (principal is null)
            return Login(context, html, selected, "Wrong username or password.", status: 401, returnUrl: returnUrl);
        await context.SignInAsync(principal);
        return Results.Redirect(returnUrl ?? (selected == "Customer" ? "/shop" : "/home"));
    }

    private static async Task<IResult> RegisterPage(HttpContext context, Html html, Database database, string role, string? error = null, int status = 200)
    {
        if (Role(role) is not { } selected || selected == "Admin") return Results.NotFound();
        if (context.User.Identity?.IsAuthenticated == true) return Results.Redirect("/home");
        // After an error, keep what was typed. The password is never sent back.
        var typed = HttpMethods.IsPost(context.Request.Method) ? await context.Request.ReadFormAsync(context.RequestAborted) : FormCollection.Empty;
        string Kept(string key) => $" value='{Encode(typed[key].ToString())}'";
        var fields = Input("First name", "first_name", 30, extra: Kept("first_name")) + Input("Middle name", "middle_name", 30, required: false, extra: Kept("middle_name")) +
            Input("Last name", "last_name", 30, extra: Kept("last_name")) + Input("Username", "username", 30, extra: "autocomplete='username'" + Kept("username")) +
            Input("Password (12–128 characters)", "password", AccountAccess.PasswordLimit, "password", extra: "minlength='12' autocomplete='new-password'") +
            Input("Email", "email", 100, "email", extra: Kept("email")) + Input("Phone", "phone", 11, "tel", extra: "pattern='[0-9]{11}' inputmode='numeric'" + Kept("phone")) +
            Input("Date of birth", "dob", type: "date", required: false, extra: Kept("dob"));
        if (selected == "Rider")
        {
            var zones = database.IsConfigured
                ? await database.QueryAsync("SELECT zone_id, zone_name FROM dbo.h_ZoneList ORDER BY zone_name", context.RequestAborted)
                : [];
            fields += Input("Vehicle type", "vehicle_type", 30, extra: Kept("vehicle_type")) + Input("Plate number", "plate_no", 15, extra: Kept("plate_no")) +
                Input("License number", "license_no", 20, extra: Kept("license_no")) +
                Select("Delivery zone", "zone_id", zones.Select(z => (z.Text("zone_id"), z.Text("zone_name"))), typed["zone_id"].ToString());
            if (zones.Count == 0) error ??= "A delivery zone is required. Registration opens once an admin adds a zone.";
        }
        return html.Page(context, $"{selected} registration", "<section class='auth'>" +
            Heading(selected == "Customer" ? "Create an account" : $"{selected} registration", "Enter your details to register.") + Notice(error) +
            html.Post(context, $"/register/{selected}", fields, "Register") +
            $"<div class='actions'>{Link($"/login/{selected}", "Already registered? Log in")}</div></section>", status);
    }

    private static async Task<IResult> Register(HttpContext context, Html html, Database database, AccountAccess access, string role)
    {
        if (Role(role) is not { } selected || selected == "Admin") return Results.NotFound();
        if (context.User.Identity?.IsAuthenticated == true) return Results.Redirect("/home");
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        // Sign-in removes invisible characters from the username, so it must be saved without them.
        string Field(string key) => key is "username" or "email" ? Clean(form[key].ToString()) : form[key].ToString().Trim();
        bool Size(string key, int max) => Field(key).Length > 0 && Field(key).Length <= max;
        var password = form["password"].ToString();
        var dob = Field("dob");
        DateOnly? birthday = DateOnly.TryParseExact(dob, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
        if (!Size("first_name", 30) || !Size("last_name", 30) || Field("middle_name").Length > 30 ||
            !Size("username", 30) || !AccountAccess.ValidNewPassword(password) || !Size("email", 100) ||
            !MailAddress.TryCreate(Field("email"), out var email) || email.Address != Field("email") ||
            Field("phone").Length != 11 || !Field("phone").All(char.IsAsciiDigit) ||
            (dob.Length != 0 && (birthday is null || birthday > Clock.Today)))
            return await RegisterPage(context, html, database, selected, "Check your password (12–128 characters), email, date of birth and 11-digit phone number.", 400);
        if (!database.IsConfigured) return await RegisterPage(context, html, database, selected, "The database connection has not been configured.", 503);
        var args = new List<Microsoft.Data.SqlClient.SqlParameter>
        {
            Database.Text("@first_name", Field("first_name"), 30), Database.Text("@middle_name", Field("middle_name"), 30),
            Database.Text("@last_name", Field("last_name"), 30), Database.Text("@username", Field("username"), 30),
            Database.Text("@password_hash", access.Hash(Field("username"), password), 256), Database.Text("@email", Field("email"), 100),
            Database.Text("@phone", Field("phone"), 11, true), Database.Date("@dob", birthday)
        };
        if (selected == "Rider")
        {
            if (!Size("vehicle_type", 30) || !Size("plate_no", 15) || !Size("license_no", 20) ||
                !int.TryParse(Field("zone_id"), out var zoneId) || zoneId <= 0)
                return await RegisterPage(context, html, database, selected, "Choose a zone and enter the vehicle, plate and license details.", 400);
            args.AddRange([Database.Text("@vehicle_type", Field("vehicle_type"), 30), Database.Text("@plate_no", Field("plate_no"), 15),
                Database.Text("@license_no", Field("license_no"), 20), Database.Int("@zone_id", zoneId)]);
        }
        var code = await database.ExecuteAsync($"dbo.{selected}_Register", context.RequestAborted, args.ToArray());
        return code == 0 ? Results.Redirect($"/login/{selected}?registered=true") :
            await RegisterPage(context, html, database, selected, code == -2 ? "A username, email, plate or license is already registered. Check your details." : CodeMessage(code), 400);
    }
}
