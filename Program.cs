using System.Threading.RateLimiting;
using Marketplace;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<Database>();
builder.Services.AddSingleton<DatabaseSetup>();
builder.Services.AddSingleton<Html>();
builder.Services.AddScoped<IPasswordHasher<string>, PasswordHasher<string>>();
builder.Services.AddScoped<AccountAccess>();
builder.Services.AddScoped<SessionEvents>();
builder.Services.AddAntiforgery();
// Keep sign-in and form keys across restarts when a folder is configured (Docker mounts a volume there).
if (builder.Configuration["DataProtection:Path"] is { Length: > 0 } keys)
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keys)).SetApplicationName("Dawra");
builder.Services.AddHostedService<OrderWorker>();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealth>("database");
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.EventsType = typeof(SessionEvents);
    options.Cookie.Name = "Dawra.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.LoginPath = "/";
    options.AccessDeniedPath = "/denied";
    options.ExpireTimeSpan = TimeSpan.FromHours(4);
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("account", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions
        { PermitLimit = 12, Window = TimeSpan.FromMinutes(1) }));
    // Checkout, reviews and other order actions: per signed-in user.
    options.AddPolicy("orders", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions
        { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();
// Create or upgrade the database before serving requests. `--setup-only` does this and exits (used by CI and Docker).
if (app.Configuration.GetValue("Database:AutoMigrate", true) || args.Contains("--setup-only"))
    await app.Services.GetRequiredService<DatabaseSetup>().RunAsync(CancellationToken.None);
if (args.Contains("--setup-only")) return;
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    context.Response.Headers.CacheControl = "no-cache, no-store";
    context.Response.Headers.Pragma = "no-cache";
    var html = context.RequestServices.GetRequiredService<Html>();
    try
    {
        await next(context);
    }
    catch (AntiforgeryValidationException) when (!context.Response.HasStarted)
    {
        await html.Page(context, "Form expired", Html.Heading("This form has expired", "Go back to your workspace and reopen the form.") +
            Html.Link("/", "Back to start"), 400).ExecuteAsync(context);
    }
    catch (BadHttpRequestException ex) when (!context.Response.HasStarted)
    {
        await html.Page(context, "Try again", Html.Heading("We couldn’t read that request", "Go back to your workspace and open the page again.") +
            Html.Link("/", "Back to start"), ex.StatusCode).ExecuteAsync(context);
    }
    catch (SqlException ex) when (!context.Response.HasStarted && ex.Number is 2601 or 2627 or 1205)
    {
        app.Logger.LogWarning("Conflicting write on {Path} ({Number}) request {TraceId}",
            context.Request.Path, ex.Number, context.TraceIdentifier);
        await html.Page(context, "Conflict", Html.Heading("This record changed",
            "Refresh the page and check the latest values before trying again.") +
            Html.Link("/home", "My workspace"), 409).ExecuteAsync(context);
    }
    catch (SqlException ex) when (!context.Response.HasStarted)
    {
        app.Logger.LogError("Database error {Number} in {Procedure} on {Path} request {TraceId}",
            ex.Number, ex.Procedure, context.Request.Path, context.TraceIdentifier);
        await html.Page(context, "Database unavailable", Html.Heading("We couldn’t complete that action", "Check that SQL Server is running, then try again.") +
            Html.Link("/", "Back to start"), 503).ExecuteAsync(context);
    }
    catch (Exception ex) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
    {
        app.Logger.LogError("Unexpected {ExceptionType} on {Path} request {TraceId}",
            ex.GetType().Name, context.Request.Path, context.TraceIdentifier);
        await html.Page(context, "Unexpected error", Html.Heading("Something went wrong",
            $"Reference {context.TraceIdentifier}") + Html.Link("/", "Home"), 500).ExecuteAsync(context);
    }
});
app.UseStatusCodePages(async status =>
{
    var context = status.HttpContext;
    int code = context.Response.StatusCode;
    var (title, heading, text) = code switch
    {
        404 => ("Not found", "We couldn’t find that page",
            "It may belong to another account or no longer exist. Use the menu to go back to your workspace."),
        429 => ("Too many attempts", "Please wait a minute", "You tried this many times in a short while. Wait a minute, then try again."),
        >= 500 => ("Something went wrong", "Something went wrong", "Go back to your workspace and open the page again."),
        _ => ("Try again", "We couldn’t read that request", "Go back to your workspace and open the page again.")
    };
    var html = context.RequestServices.GetRequiredService<Html>();
    await html.Page(context, title, Html.Heading(heading, text) +
        Html.Link(context.User.Identity?.IsAuthenticated == true ? "/home" : "/", "Back to my workspace"), code).ExecuteAsync(context);
});
// Photos and fonts never change under the same name, so browsers may keep them; styles are checked again on every page.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = file =>
    {
        file.Context.Response.Headers.Remove("Pragma");
        file.Context.Response.Headers.CacheControl =
            file.Context.Request.Path.StartsWithSegments("/images") || file.Context.Request.Path.StartsWithSegments("/fonts") ? "public, max-age=604800" : "no-cache";
    }
});
// The public JavaScript requires no session lookup.
app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method) && context.Request.Path == "/assets/app.js")
        { await Results.Text(Assets.Script, "text/javascript").ExecuteAsync(context); return; }
    await next(context);
});
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.Use(async (context, next) =>
{
    if (HttpMethods.IsPost(context.Request.Method))
        await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
    await next(context);
});

app.MapGet("/denied", (HttpContext context, Html html) => html.Page(context, "Access denied",
    Html.Heading("This page belongs to another role", "Return to your own workspace to continue.") +
    Html.Link("/home", "My workspace"), 403));
Accounts.Map(app);
Workspaces.Map(app);
PartnerHome.Map(app);
RiderHome.Map(app);
Shop.Map(app);
PartnerMenu.Map(app);
PartnerStore.Map(app);
Photos.Map(app);
Reports.Map(app);
AdminManagement.Map(app);
Platform.Map(app);
app.Run();

public partial class Program;
