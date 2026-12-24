using System.Globalization;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;

namespace Marketplace;

public sealed class Html(IAntiforgery antiforgery)
{
    public static readonly string[] Roles = ["Customer", "Partner", "Rider", "Admin"];

    public static string Encode(object? value) => WebUtility.HtmlEncode(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");

    public string Post(HttpContext context, string action, string fields, string label, string? confirm = null,
        string? ariaLabel = null, string? formClass = null, bool? on = null)
    {
        var token = antiforgery.GetAndStoreTokens(context);
        var confirmation = confirm is null ? "" : $" data-confirm='{Encode(confirm)}'";
        var css = formClass is null ? "" : $" class='{Encode(formClass)}'";
        var aria = (ariaLabel is null ? "" : $" aria-label='{Encode(ariaLabel)}'") + (on is null ? "" : $" role='switch' aria-checked='{(on.Value ? "true" : "false")}'");
        // A form that carries a photo has to be sent in parts.
        var parts = fields.Contains("type='file'", StringComparison.Ordinal) ? " enctype='multipart/form-data'" : "";
        return $"<form method='post' action='{Encode(action)}'{parts}{css}{confirmation}>" +
            Hidden(token.FormFieldName, token.RequestToken) + fields +
            $"<button type='submit'{aria}>{Encode(label)}</button></form>";
    }

    public IResult Page(HttpContext context, string title, string content, int status = 200)
    {
        bool arabic = Localizer.IsArabic(context);
        var back = Uri.EscapeDataString(context.Request.Path + context.Request.QueryString);
        var theme = context.Request.Cookies["dawra.theme"] is "light" or "dark" ? context.Request.Cookies["dawra.theme"] : null;
        var switches = "<div class='switches'>" +
            (arabic ? $"<a class='lang' href='/lang/en?back={back}' lang='en' hreflang='en'>English</a>"
                    : $"<a class='lang' href='/lang/ar?back={back}' lang='ar' hreflang='ar'>العربية</a>") +
            $"<a class='theme-toggle' href='/theme/{(theme == "dark" ? "light" : "dark")}?back={back}' aria-label='{(theme == "dark" ? "Switch to light theme" : "Switch to dark theme")}'>" +
            "<span aria-hidden='true'></span></a></div>";
        bool signedIn = context.User.Identity?.IsAuthenticated == true, customer = context.User.IsInRole("Customer");
        // Everyday pages sit in the menu (a bar at the bottom on phones). Customers find the rest on their account page,
        // the other roles in a small menu in the corner.
        var navigation = !signedIn ? "" : customer ? Flow.Navigation(context) + NavLink(context, "/home", "Account", icon: "account")
            : (context.User.IsInRole("Partner") ? NavLink(context, "/home", "Orders", icon: "orders")
                : context.User.IsInRole("Rider") ? NavLink(context, "/home", "Deliveries", icon: "scooter")
                : NavLink(context, "/home", "Dashboard", icon: "home")) + Flow.Navigation(context);
        var corner = !signedIn ? "<a class='for-business' href='/#roles'>For businesses &amp; riders</a><a class='button nav-signin' href='/login/customer'>Log in</a>"
            : customer ? "" : "<details class='corner-menu'><summary aria-label='Account menu'>" + Icon("account") + "</summary><div>" +
                NavLink(context, "/account/password", "Password") + Post(context, "/logout", "", "Log out") + "</div></details>";
        var page = $$"""
        <!doctype html>
        <html lang='{{(arabic ? "ar" : "en")}}' dir='{{(arabic ? "rtl" : "ltr")}}'{{(theme is null ? "" : $" data-theme='{theme}'")}}>
        <head>
          <meta charset='utf-8'>
          <meta name='viewport' content='width=device-width, initial-scale=1'>
          <meta name='color-scheme' content='{{(theme == "dark" ? "dark" : "light")}}'>
          <title>{{Encode(arabic ? Localizer.Text(context, title) : title)}} · {{(arabic ? "دورة" : "Dawra")}}</title>
          <link rel='icon' href='/images/dawra-icon.png' type='image/png'>
          <link rel='preload' href='/fonts/cairo-{{(arabic ? "arabic" : "latin")}}.woff2' as='font' type='font/woff2' crossorigin>
          <link rel='stylesheet' href='/dawra.css'>
          <script src='/assets/app.js' defer></script>
        </head>
        <body data-page='{{Encode(context.Request.Path.Value)}}' data-role='{{Roles.FirstOrDefault(context.User.IsInRole)}}'{{(IsLive(context, status) ? " data-live='/live' data-live-text='Orders changed.' data-live-button='Refresh'" : "")}}>
          <a class='skip' href='#content'>Skip to content</a>
          <header class='site-header'><div class='header-inner'><a class='brand' href='/' aria-label='{{(arabic ? "دورة، الصفحة الرئيسية" : "Dawra home")}}'><span class='brand-mark' aria-hidden='true'>{{(arabic ? "د" : "d")}}</span>{{(arabic ? "دورة" : "dawra")}}</a>
          {{(navigation.Length == 0 ? "" : $"<nav class='main-nav' aria-label='Main navigation'>{navigation}</nav>")}}<div class='corner'>{{corner}}{{switches}}</div></div></header>
          <div class='progress' role='status' hidden>Loading…</div>
          <main id='content'>{{content}}</main>
          <footer class='site-footer'><div class='footer-inner'><span>{{(arabic ? "دورة، توصيل محلي في القاهرة" : "Dawra, local delivery in Cairo")}}</span></div></footer>
        </body>
        </html>
        """;
        return Results.Content(arabic ? Localizer.Translate(page) : page, "text/html; charset=utf-8", statusCode: status);
    }

    // Pages that show orders refresh themselves when an order they show changes.
    private static bool IsLive(HttpContext context, int status) =>
        status == 200 && context.User.Identity?.IsAuthenticated == true &&
        (context.Request.Path.Value?.TrimEnd('/') is "/partner" or "/rider" or "/admin" or "/customer" ||
         context.Request.Path.StartsWithSegments("/shop/orders"));

    public static string NavLink(HttpContext context, string url, string label, int badge = 0, string? icon = null)
    {
        var path = context.Request.Path.Value?.TrimEnd('/');
        bool current = url switch
        {
            "/home" => path is "/admin" or "/customer" or "/partner" or "/rider" or "/account/password" or "/shop/addresses" or "/shop/cards" or "/shop/favorites",
            "/account/password" => path == url,
            "/shop" => path == "/shop" || context.Request.Path.StartsWithSegments("/shop/business") || context.Request.Path.StartsWithSegments("/shop/product"),
            _ => context.Request.Path.StartsWithSegments(url)
        };
        return $"<a href='{Encode(url)}'{(current ? " aria-current='page'" : "")}>{(icon is null ? "" : Icon(icon))}<span>{Encode(label)}</span>" +
            (badge > 0 ? $"<span class='badge'>{badge}</span>" : "") + "</a>";
    }

    // Line icons drawn with the text color.
    public static string Icon(string name) => "<svg class='icon' viewBox='0 0 24 24' aria-hidden='true'>" + name switch
    {
        "browse" => "<circle cx='12' cy='12' r='9'/><circle cx='12' cy='12' r='4.5'/>",
        "cart" => "<path d='M5 8h14l-1.2 11.2a1 1 0 0 1-1 .8H7.2a1 1 0 0 1-1-.8zM8.5 8V7a3.5 3.5 0 0 1 7 0v1'/>",
        "orders" => "<path d='M6 3.5h12v17l-3-2-3 2-3-2-3 2zM9 8.5h6M9 12.5h6'/>",
        "account" => "<circle cx='12' cy='8' r='4'/><path d='M4.5 20.5c.8-4 3.8-6 7.5-6s6.7 2 7.5 6'/>",
        "home" => "<path d='M4 11.5 12 4.5l8 7V20h-5.5v-5h-5v5H4z'/>",
        "manage" => "<path d='M4 9.5 5.5 4h13L20 9.5M5 11v9h14v-9M4 9.5a2.7 2.7 0 0 0 5.3 0 2.7 2.7 0 0 0 5.4 0 2.7 2.7 0 0 0 5.3 0M10 20v-5h4v5'/>",
        "reports" => "<path d='M5 20v-7M12 20V5M19 20v-10M3 20.5h18'/>",
        "search" => "<circle cx='10.5' cy='10.5' r='6.5'/><path d='m15.5 15.5 5 5'/>",
        "filter" => "<path d='M4 7h9M19 7h1M4 17h1M11 17h9'/><circle cx='16' cy='7' r='2.5'/><circle cx='8' cy='17' r='2.5'/>",
        "pin" => "<path d='M12 21s7-6.2 7-11.5a7 7 0 0 0-14 0C5 14.8 12 21 12 21z'/><circle cx='12' cy='9.5' r='2.5'/>",
        "heart" => "<path d='M12 20S4 15 4 9.3A4.3 4.3 0 0 1 12 7a4.3 4.3 0 0 1 8 2.3C20 15 12 20 12 20z'/>",
        "card" => "<path d='M3.5 6h17v12h-17zM3.5 10h17'/>",
        "scooter" => "<circle cx='5.5' cy='17.5' r='2.5'/><circle cx='18.5' cy='17.5' r='2.5'/><path d='M8 17.5h6.5l3-5.5L15.5 6H13M3 14.5C3 12 5 11 7.5 11H12v6.5M17.5 12l1 3'/>",
        "cash" => "<path d='M3 7h18v10H3z'/><circle cx='12' cy='12' r='2.6'/><path d='M6 10v4M18 10v4'/>",
        "clock" => "<circle cx='12' cy='12' r='8.5'/><path d='M12 7.5V12l3 2'/>",
        "camera" => "<path d='M4 8h3.5L9 5.5h6L16.5 8H20v11H4z'/><circle cx='12' cy='13' r='3.4'/>",
        "calendar" => "<path d='M4.5 6h15v14h-15zM4.5 10.5h15M8.5 3.5V8M15.5 3.5V8'/>",
        "plus" => "<path d='M12 5v14M5 12h14'/>",
        "menu" => "<path d='M7 3.5v17M4.5 3.5v5a2.5 2.5 0 0 0 5 0v-5M17 20.5v-7M17 13.5c-2 0-3-2-3-5s1.3-5 3-5z'/>",
        "key" => "<circle cx='8' cy='12' r='4'/><path d='M12 12h8.5v3.5M17 12v3'/>",
        _ => ""
    } + "</svg>";

    public static string Input(string label, string name, int length = 0, string type = "text", bool required = true, string extra = "") =>
        $"<label>{Encode(label)}<input type='{Encode(type)}' name='{Encode(name)}' " +
        (length > 0 ? $"maxlength='{length}' " : "") + (required ? "required " : "") + extra + "></label>";

    public static string Hidden(string name, object? value) => $"<input type='hidden' name='{Encode(name)}' value='{Encode(value)}'>";

    public static string Select(string label, string name, IEnumerable<(string Value, string Label)> options, string? selected = null) =>
        $"<label>{Encode(label)}<select required name='{Encode(name)}'><option value=''>Select an option</option>" +
        string.Concat(options.Select(o => $"<option value='{Encode(o.Value)}'{(o.Value == selected ? " selected" : "")}>{Encode(o.Label)}</option>")) +
        "</select></label>";

    public static string Link(string href, string label, string css = "button secondary") =>
        $"<a href='{Encode(href)}' class='{Encode(css)}'>{Encode(label)}</a>";

    public static string Notice(string? message, bool success = false) => string.IsNullOrEmpty(message) ? "" :
        $"<p class='notice {(success ? "success" : "error")}' role='{(success ? "status" : "alert")}'>{Encode(message)}</p>";

    public static string Heading(string title, string description = "") =>
        $"<div class='page-heading'><h1>{Encode(title)}</h1>" + (description.Length > 0 ? $"<p>{Encode(description)}</p>" : "") + "</div>";

    public static string Table(string title, IEnumerable<Row> rows, params (string Key, string Label)[] columns)
    {
        var body = string.Concat(rows.Select(row => "<tr>" + string.Concat(columns.Select(c =>
            $"<td data-label='{Encode(c.Label)}'>{Encode(Format(row.GetValueOrDefault(c.Key)))}</td>")) + "</tr>"));
        if (body.Length == 0) return $"<section class='panel' id='{Flow.Slug(title)}'><h2>{Encode(title)}</h2><p class='muted'>No records to show.</p></section>";
        return $"<section class='panel' id='{Flow.Slug(title)}'><h2>{Encode(title)}</h2><div class='table-scroll'><table aria-label='{Encode(title)}'><thead><tr>" +
                        string.Concat(columns.Select(c => $"<th scope='col'>{Encode(c.Label)}</th>")) + "</tr></thead><tbody>" + body + "</tbody></table></div></section>";
    }

    public static string Format(object? value) => value switch
    {
        null => "—",
        decimal number => number.ToString("0.00", CultureInfo.InvariantCulture),
        bool flag => flag ? "Yes" : "No",
        DateTime timestamp => timestamp.TimeOfDay == TimeSpan.Zero ? timestamp.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) : timestamp.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture),
        TimeSpan time => time.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "—"
    };

    public static string Hours(object? opening, object? closing) =>
        opening is TimeSpan open && closing is TimeSpan close && open == close ? "Open 24 hours" : $"Hours {Format(opening)} to {Format(closing)}";

    public static int UserId(HttpContext context) => int.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

    public static string CodeMessage(int code) => code switch
    {
        -1 => "Some details are invalid. Check the form and try again.",
        -2 => "This record already exists. Choose different details.",
        -3 => "You don’t have permission for this action. Check your account or select a record you manage.",
        -4 => "This record’s current status prevents the action. Refresh the page and check its status.",
        -5 => "This business does not serve the active address. Change the address or choose a business in the same zone.",
        -6 => "You can order at most 10 of one product. Lower the quantity.",
        -7 => "This payment could not be made. Choose a valid card, Cash, or a wallet with enough balance.",
        -8 => "No rider is available in this zone. Try again in a few minutes.",
        -9 => "There’s nothing to process. Check the selected record and try again.",
        _ => "The action couldn’t be completed. Refresh the page and try again."
    };
}
