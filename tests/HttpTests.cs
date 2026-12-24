using System.Net;
using Marketplace;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Dawra.Tests;

// Runs the real web app in memory and checks it over HTTP.
public sealed class DawraApp : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Database:AutoMigrate", "false");
        builder.UseSetting("Orders:BackgroundWork", "false");
        builder.UseSetting("ConnectionStrings:Marketplace", SqlDatabase.Available ? SqlDatabase.Connection : "");
    }

    // A ready session cookie, because the sign-in form allows only a few tries a minute from one address.
    public async Task<HttpClient> SignedInAsync(string role, string username)
    {
        using var scope = Services.CreateScope();
        var principal = await scope.ServiceProvider.GetRequiredService<AccountAccess>().AuthenticateAsync(username, "DawraDemo123!", char.ToUpperInvariant(role[0]) + role[1..], CancellationToken.None);
        Assert.NotNull(principal);
        var options = Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var ticket = new AuthenticationTicket(principal, new AuthenticationProperties
            { IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) }, CookieAuthenticationDefaults.AuthenticationScheme);
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
        return client;
    }
}

public class HttpTests(DawraApp app) : IClassFixture<DawraApp>
{
    private HttpClient Client() => app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Theory]
    [InlineData("/")]
    [InlineData("/login/customer")]
    [InlineData("/register/partner")]
    [InlineData("/dawra.css")]
    [InlineData("/assets/app.js")]
    public async Task PublicPagesLoadWithSecurityHeaders(string path)
    {
        var response = await Client().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Theory]
    [InlineData("/shop/cart")]
    [InlineData("/partner")]
    [InlineData("/account/password")]
    [InlineData("/live")]
    public async Task PrivatePagesSendVisitorsToSignIn(string path)
    {
        var response = await Client().GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("ReturnUrl=" + Uri.EscapeDataString(path), response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task FormsWithoutTheirTokenAreRejected()
    {
        var response = await Client().PostAsync("/login/customer", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["username"] = "customer_demo", ["password"] = "DawraDemo123!" }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task HealthReportsTheDatabase()
    {
        var response = await Client().GetAsync("/health");
        Assert.Equal(SqlDatabase.Available ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [SqlFact]
    public async Task ZonesApiListsTheDemoZones()
    {
        var body = await Client().GetStringAsync("/api/v1/zones");
        Assert.Contains("Maadi", body);
    }

    [Fact]
    public async Task ArabicPagesAreRightToLeftAndTranslated()
    {
        var client = Client();
        client.DefaultRequestHeaders.Add("Cookie", "dawra.lang=ar");
        var html = await client.GetStringAsync("/login/customer");
        Assert.Contains("<html lang='ar' dir='rtl'", html);
        Assert.Contains("تسجيل الدخول", html);
        Assert.DoesNotContain(">Log in<", html);
    }

    [Theory]
    [InlineData("/login/customer")]
    [InlineData("/register/customer")]
    [InlineData("/register/partner")]
    public async Task EveryFieldHasALabelAndEveryButtonHasAName(string path)
    {
        var html = await Client().GetStringAsync(path);
        var unlabeled = System.Text.RegularExpressions.Regex.Matches(html, "<input (?![^>]*type='hidden')[^>]*>")
            .Where(m => !html[..m.Index].EndsWith("<label>", StringComparison.Ordinal) &&
                        html.LastIndexOf("<label>", m.Index, StringComparison.Ordinal) < html.LastIndexOf("</label>", m.Index, StringComparison.Ordinal))
            .Select(m => m.Value).ToList();
        Assert.Empty(unlabeled);
        Assert.DoesNotMatch("<button[^>]*>\\s*</button>", html);
    }
}
