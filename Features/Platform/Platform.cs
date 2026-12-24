using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using static Marketplace.Database;
using static Marketplace.Html;

namespace Marketplace;

// Health check, live page updates, password change and the read-only JSON API.
public static class Platform
{
    public static void Map(WebApplication app)
    {
        app.MapHealthChecks("/health");
        // Language and theme are remembered for a year in plain cookies (no personal data).
        app.MapGet("/lang/{code}", (HttpContext c, string code, string? back) => Remember(c, Localizer.Cookie, code is "ar" ? "ar" : "en", back));
        app.MapGet("/theme/{mode}", (HttpContext c, string mode, string? back) => Remember(c, "dawra.theme", mode is "dark" ? "dark" : "light", back));
        app.MapGet("/live", Live).RequireAuthorization();
        // These addresses only receive forms. Opening one (a language switch after a review, a sign-in that
        // returns to it, the address bar) goes to the page the form is on.
        foreach (var (form, page) in new[] { ("/shop/checkout/review", "/shop/cart"), ("/shop/checkout/place", "/shop/cart"),
            ("/customer/address", "/shop/addresses"), ("/partner/accept", "/partner"), ("/partner/reject", "/partner"), ("/rider/delivery", "/rider"),
            ("/rider/availability", "/rider"), ("/admin/approval", "/admin"), ("/logout", "/") })
            app.MapGet(form, () => Results.Redirect(page));
        app.MapGet("/account/password", PasswordPage).RequireAuthorization();
        app.MapPost("/account/password", ChangePassword).RequireAuthorization().RequireRateLimiting("account");

        var api = app.MapGroup("/api/v1");
        api.MapGet("/zones", async (Database db, HttpContext c) =>
            Results.Ok((await db.QueryAsync("SELECT zone_id, zone_name FROM dbo.h_ZoneList ORDER BY zone_name", c.RequestAborted))
                .Select(z => new { id = z.Number("zone_id"), name = z.Text("zone_name") })));
        api.MapGet("/zones/{id:int}/stores", async (int id, Database db, HttpContext c) =>
            Results.Ok((await db.QueryAsync("""
                SELECT business_id, name, business_type, expected_delivery_time FROM dbo.Business
                WHERE zone_id = @zone AND status = 'Active' ORDER BY name
                """, c.RequestAborted, Int("@zone", id)))
                .Select(b => new { id = b.Number("business_id"), name = b.Text("name"), type = b.Text("business_type"),
                    deliveryMinutes = b.Number("expected_delivery_time") })));
        api.MapGet("/orders/{id:int}/timeline", Timeline).RequireAuthorization(p => p.RequireRole("Customer"));
    }

    private static IResult Remember(HttpContext c, string name, string value, string? back)
    {
        c.Response.Cookies.Append(name, value, new CookieOptions
            { MaxAge = TimeSpan.FromDays(365), SameSite = SameSiteMode.Lax, HttpOnly = true, IsEssential = true });
        return Results.Redirect(Accounts.LocalReturn(back) ?? "/");
    }

    // Server-sent events: tells the page when something it shows has changed.
    private static async Task Live(HttpContext c, Database db)
    {
        c.Response.Headers.ContentType = "text/event-stream";
        c.Response.Headers.CacheControl = "no-cache";
        var ct = c.RequestAborted;
        long last = -1;
        var quietSince = DateTime.UtcNow;
        try
        {
            for (int round = 0; round < 400 && !ct.IsCancellationRequested; round++)
            {
                long stamp = Convert.ToInt64((await db.QueryAsync("SELECT stamp FROM dbo.h_LiveStamp(@id)", ct, Int("@id", UserId(c)))).Single()["stamp"]);
                if (stamp != last)
                {
                    await c.Response.WriteAsync($"data: {stamp}\n\n", ct);
                    last = stamp;
                    quietSince = DateTime.UtcNow;
                }
                else if (DateTime.UtcNow - quietSince > TimeSpan.FromSeconds(20))
                {
                    await c.Response.WriteAsync(": still here\n\n", ct);
                    quietSince = DateTime.UtcNow;
                }
                await c.Response.Body.FlushAsync(ct);
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
        }
        catch (OperationCanceledException) { }
        // End the stream quietly: the browser connects again by itself, but gives up after an error page.
        catch (Microsoft.Data.SqlClient.SqlException) { }
    }

    private static async Task<IResult> Timeline(int id, HttpContext c, Database db)
    {
        var owned = await db.QueryAsync("""
            SELECT 1 AS mine FROM dbo.Orders o JOIN dbo.Cart k ON k.cart_id = o.cart_id WHERE o.order_id = @o AND k.customer_id = @me
            """, c.RequestAborted, Int("@o", id), Int("@me", UserId(c)));
        if (owned.Count == 0) return Results.NotFound();
        var events = await db.QueryAsync("SELECT * FROM dbo.h_OrderTimeline(@o) ORDER BY event_id", c.RequestAborted, Int("@o", id));
        return Results.Ok(events.Select(e => new { part = e["suborder_id"], store = e.Text("business_name"), status = e.Text("status"),
            at = Convert.ToDateTime(e["happened_at"]).ToString("s") }));
    }

    private static IResult PasswordPage(HttpContext c, Html html, string? result = null) =>
        html.Page(c, "Change password", "<section class='auth'>" +
            Heading("Change password", "Use 12 to 128 characters. You stay signed in here and are signed out everywhere else.") +
            Flow.Message(c, ("changed", "Password changed.")) +
            html.Post(c, "/account/password",
                Input("Current password", "current", AccountAccess.PasswordLimit, "password", extra: "autocomplete='current-password'") +
                Input("New password", "password", AccountAccess.PasswordLimit, "password", extra: "minlength='12' autocomplete='new-password'") +
                Input("Repeat new password", "repeat", AccountAccess.PasswordLimit, "password", extra: "minlength='12' autocomplete='new-password'"),
                "Change password") + "</section>");

    private static async Task<IResult> ChangePassword(HttpContext c, Database db, AccountAccess access)
    {
        var f = await c.Request.ReadFormAsync(c.RequestAborted);
        var username = c.User.Identity!.Name!;
        var role = new[] { "Admin", "Customer", "Partner", "Rider" }.First(c.User.IsInRole);
        string current = f["current"].ToString(), next = f["password"].ToString();
        if (next != f["repeat"].ToString() || !AccountAccess.ValidNewPassword(next)) return Flow.Done("/account/password", -1, "changed", "password");
        if (await access.AuthenticateAsync(username, current, role, c.RequestAborted) is null) return Flow.Done("/account/password", -3, "changed", "password");
        int code = await db.ExecuteAsync("dbo.Change_Password", c.RequestAborted, Int("@user_id", UserId(c)),
            Text("@password_hash", access.Hash(username, next), 256));
        if (code != 0) return Flow.Done("/account/password", code, "changed", "password");
        // The session key changed, so sign in again with the new one.
        var principal = await access.AuthenticateAsync(username, next, role, c.RequestAborted);
        if (principal is not null) await c.SignInAsync(principal);
        return Flow.Done("/account/password", 0, "changed");
    }
}

public sealed class DatabaseHealth(Database db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        if (!db.IsConfigured) return HealthCheckResult.Unhealthy("No database connection is configured.");
        try
        {
            await db.QueryAsync("SELECT 1 AS ok", ct);
            return HealthCheckResult.Healthy();
        }
        catch (Exception error)
        {
            return HealthCheckResult.Unhealthy("SQL Server is not reachable.", error);
        }
    }
}
