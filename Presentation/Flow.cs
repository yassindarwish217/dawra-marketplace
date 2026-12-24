using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using static Marketplace.Html;

namespace Marketplace;

internal static class Flow
{
    public static string Field(this IFormCollection form, string key) => form[key].ToString().Trim();
    public static bool Size(this IFormCollection form, string key, int max, bool optional = false) =>
        form.Field(key).Length <= max && (optional || form.Field(key).Length > 0);
    public static bool Positive(string? value, out int number) => int.TryParse(value, out number) && number > 0;
    public static bool IsoDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    public static bool Amount(string? value, out decimal amount) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount) &&
        amount is >= 0 and <= 99999999.99m && decimal.Round(amount, 2) == amount;
    public static SqlParameter Id(string key, int? value) => new(key, SqlDbType.Int) { Value = (object?)value ?? DBNull.Value };
    public static SqlParameter Money(string key, decimal value) => new(key, SqlDbType.Decimal) { Precision = 10, Scale = 2, Value = value };
    public static SqlParameter Time(string key, TimeOnly? value) => new(key, SqlDbType.Time) { Value = (object?)value?.ToTimeSpan() ?? DBNull.Value };
    public static string Panel(string title, string body) => $"<section class='panel' id='{Slug(title)}'><h2>{Encode(title)}</h2>{body}</section>";
    public static string Slug(string title) => new string(title.ToLowerInvariant().Select(ch => char.IsAsciiLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
    public static string JumpLinks(params string[] titles) =>
        "<nav class='jump' aria-label='On this page'>" + string.Concat(titles.Select(t => $"<a href='#{Slug(t)}'>{Encode(t)}</a>")) + "</nav>";

    // Shows where one part of an order is in its journey: placed, store accepted, rider assigned, picked up, delivered.
    public static string Tracker(string status, object? placed, object? assigned, object? pickedUp, object? delivered)
    {
        string[] labels = ["Placed", "Store accepted", "Rider assigned", "Picked up", "Delivered"];
        object?[] times = [placed, null, assigned, pickedUp, delivered];
        int reached = status switch { "Placed" => 0, "Accepted" => 1, "Assigned" => 2, "Picked Up" => 3, "Delivered" => 4, _ => -1 };
        var steps = labels.Select((label, i) =>
        {
            string css = status == "Delivered" || i < reached ? "done" : i == reached ? "now" : "";
            string time = times[i] is DateTime at ? $"<small>{at.ToString("dd MMM, HH:mm", CultureInfo.InvariantCulture)}</small>" : "";
            return $"<li class='{css}'>{Encode(label)}{time}</li>";
        });
        return $"<ol class='tracker{(status == "Cancelled" ? " cancelled" : "")}' aria-label='Progress: {Encode(status)}'>{string.Concat(steps)}</ol>";
    }
    // After a mistake a form comes back with what was typed; otherwise it shows what is saved.
    public static string Kept(HttpContext context, string key, string? saved = null) =>
        HttpMethods.IsPost(context.Request.Method) && context.Request.Form.TryGetValue(key, out var typed) ? typed.ToString() : saved ?? "";
    public static string Value(object? value) => $"value='{Encode(value)}'";
    public static string EGP(decimal value) => $"EGP {value.ToString("#,0.00", CultureInfo.InvariantCulture)}";
    // A name or description from the database: the Arabic one on Arabic pages when there is one.
    public static string Name(HttpContext context, Row row, string key) =>
        Localizer.IsArabic(context) && row.Text(key + "_ar") is { Length: > 0 } arabic ? arabic : row.Text(key);
    public static decimal Number(Row row, string key) => Convert.ToDecimal(row.GetValueOrDefault(key), CultureInfo.InvariantCulture);
    public static IEnumerable<(string Value, string Label)> Options(IEnumerable<Row> rows, string value, string label) =>
        rows.Select(row => (row.Text(value), row.Text(label)));
    public static string Pick(string label, string name, params string[] values) => Select(label, name, values.Select(value => (value, value)));
    public static string Optional(string label, string name, IEnumerable<(string Value, string Label)> options, string emptyLabel) =>
        $"<label>{Encode(label)}<select name='{Encode(name)}'><option value=''>{Encode(emptyLabel)}</option>" +
        string.Concat(options.Select(o => $"<option value='{Encode(o.Value)}'>{Encode(o.Label)}</option>")) + "</select></label>";
    // On success the page shows the message of `success`; on failure it shows the message for `about` (defaults to `success`) and the code.
    public static IResult Done(string path, int code, string success = "saved", string? about = null) =>
        Results.Redirect($"{path}{(path.Contains('?') ? '&' : '?')}result=" + (code == 0 ? Uri.EscapeDataString(success)
            : code.ToString(CultureInfo.InvariantCulture) + "&about=" + Uri.EscapeDataString(about ?? success)));
    public static string Message(HttpContext context, params (string Key, string Message)[] messages)
    {
        var result = context.Request.Query["result"].ToString();
        foreach (var option in messages)
            if (option.Key == result) return Notice(option.Message, true);
        return int.TryParse(result, out int code) && code < 0 ? Notice(Messages.For(context.Request.Query["about"].ToString(), code)) : "";
    }
    public static IResult Unavailable(HttpContext context, Html html) => html.Page(context, "Database connection required",
        Heading("Database connection required", "Configure SQL Server, then reopen this page.") + Link("/", "Back to start"), 503);

    public static string Navigation(HttpContext context)
    {
        string Item(string url, string label, string icon) => NavLink(context, url, label, icon: icon);
        if (context.User.IsInRole("Customer"))
            return Item("/shop", "Browse", "browse") +
                NavLink(context, "/shop/cart", "Cart", context.Items["ShopProfile"] is Row profile ? profile.Number("cart_items") : 0, "cart") +
                Item("/shop/orders", "Orders", "orders");
        if (context.User.IsInRole("Partner")) return Item("/partner/manage", "Menu", "menu") + Item("/partner/store", "Store", "manage") + Item("/partner/reports", "Reports", "reports");
        if (context.User.IsInRole("Rider")) return Item("/rider/reports", "Earnings", "reports");
        if (context.User.IsInRole("Admin")) return Item("/admin/manage", "Manage", "manage") + Item("/admin/reports", "Reports", "reports");
        return "";
    }
}
