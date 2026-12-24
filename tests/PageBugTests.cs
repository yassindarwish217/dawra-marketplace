using System.Net;
using System.Text.RegularExpressions;
using Marketplace;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static Marketplace.Database;

namespace Dawra.Tests;

// Regression tests for the page bugs in docs/BUG_CHECK.md, over HTTP like a browser.
public class PageBugTests(DawraApp app) : IClassFixture<DawraApp>
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private HttpClient Client(bool arabic = false)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (arabic) client.GetAsync("/lang/ar").Wait();
        return client;
    }

    private static async Task<HttpResponseMessage> Submit(HttpClient client, string page, string action, params (string Key, string Value)[] fields)
    {
        var html = await client.GetStringAsync(page);
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name='__RequestVerificationToken' value='([^']+)'").Groups[1].Value);
        return await client.PostAsync(action, new FormUrlEncodedContent(fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value))
            .Append(new("__RequestVerificationToken", token))));
    }

    private async Task<HttpClient> SignedIn(string role, string username, bool arabic = false)
    {
        var client = Client(arabic);
        var response = await Submit(client, $"/login/{role}", $"/login/{role}", ("username", username), ("password", "DawraDemo123!"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    [SqlTheory]
    [InlineData("customer", "customer_demo", "/shop/checkout/review", "/shop/cart")]
    [InlineData("customer", "customer_demo", "/shop/checkout/place", "/shop/cart")]
    [InlineData("rider", "rider_demo", "/rider/delivery", "/rider")]
    [InlineData("partner", "partner_demo", "/partner/reject", "/partner")]
    public async Task OpeningAFormAddressGoesToItsPage(string role, string user, string form, string page)
    {
        var response = await (await SignedIn(role, user)).GetAsync(form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(page, response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("/nope", HttpStatusCode.NotFound)]
    [InlineData("/login/customer?registered=abc", HttpStatusCode.BadRequest)]
    public async Task ErrorPagesAreRealPagesInArabicToo(string path, HttpStatusCode code)
    {
        var response = await Client(arabic: true).GetAsync(path);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(code, response.StatusCode);
        Assert.Contains("dir='rtl'", html);
        Assert.DoesNotMatch("<bdi>(?!English)", html);
    }

    [Fact]
    public async Task TooManyAttemptsShowsAPage()
    {
        using var own = new DawraApp();
        var client = own.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        HttpResponseMessage response = null!;
        for (int i = 0; i < 13; i++) response = await Submit(client, "/login/customer", "/login/customer", ("username", ""), ("password", ""));
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Contains("Wait a minute", await response.Content.ReadAsStringAsync());
        Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task RegistrationKeepsWhatWasTypedExceptThePassword()
    {
        var response = await Submit(Client(), "/register/customer", "/register/customer",
            ("first_name", "Mona <b>"), ("last_name", "Ali"), ("username", "mona"), ("password", "short"), ("email", "mona@example.test"), ("phone", "123"));
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("value='Mona &lt;b&gt;'", html);
        Assert.Contains("value='mona@example.test'", html);
        Assert.DoesNotContain("short", html);
    }

    [SqlFact]
    public async Task UsernamesWithInvisibleCharactersCanSignIn()
    {
        var name = "qa" + Guid.NewGuid().ToString("N")[..10];
        var response = await Submit(Client(), "/register/customer", "/register/customer", ("first_name", "Qa"), ("last_name", "Zw"),
            ("username", name[..4] + "\u200c" + name[4..] + "\u200f"), ("password", "DawraDemo123!"), ("email", name + "@example.test"), ("phone", "01000000099"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await SignedIn("customer", name);
    }

    [SqlFact]
    public async Task SendingTheSameOrderTwicePlacesItOnceAndSaysSo()
    {
        var db = app.Services.GetRequiredService<Database>();
        await db.QueryAsync("UPDATE dbo.Product SET stock = stock + 20 WHERE product_id = 2; SELECT 1 AS done", Ct);
        var name = "qa" + Guid.NewGuid().ToString("N")[..10];
        await Submit(Client(), "/register/customer", "/register/customer", ("first_name", "Qa"), ("last_name", "Twice"), ("username", name),
            ("password", "DawraDemo123!"), ("email", name + "@example.test"), ("phone", "01000000098"));
        var client = await SignedIn("customer", name);
        await Submit(client, "/account/password", "/customer/address", ("action", "add"), ("description", "شارع ٩"), ("zone_id", "1"));
        await Submit(client, "/account/password", "/shop/cart", ("action", "add"), ("product_id", "2"), ("quantity", "1"));
        var review = await (await Submit(client, "/shop/cart", "/shop/checkout/review", ("method", "Cash"))).Content.ReadAsStringAsync();
        var quote = WebUtility.HtmlDecode(Regex.Match(review, "name='quote' value='([^']+)'").Groups[1].Value);
        for (int i = 0; i < 2; i++)
            Assert.Equal("/shop/orders?result=placed", (await Submit(client, "/account/password", "/shop/checkout/place", ("quote", quote))).Headers.Location!.ToString());
        var orders = await client.GetStringAsync("/shop/orders");
        Assert.Single(Regex.Matches(orders, "class='order-card'"));

        // A review that expired or was changed is an error, not a green message.
        var bad = await Submit(client, "/account/password", "/shop/checkout/place", ("quote", "expired"));
        Assert.Contains("notice error", await client.GetStringAsync(bad.Headers.Location));
        int order = int.Parse(Regex.Match(orders, "/shop/orders/(\\d+)").Groups[1].Value);
        Assert.Equal(0, await db.ExecuteAsync("dbo.Cancel_Order", Ct, Int("@order_id", order)));
    }

    [SqlFact]
    public async Task AZoneAdminOnlySeesTheirOwnActions()
    {
        var db = app.Services.GetRequiredService<Database>();
        var zone = "QA " + Guid.NewGuid().ToString("N")[..8];
        await db.QueryAsync("INSERT INTO dbo.AdminAudit (admin_id, action, details) VALUES (1, 'Create_Zone', @d); SELECT 1 AS done", Ct, Text("@d", zone, 100));
        Assert.Contains(zone, await (await SignedIn("admin", "admin_demo")).GetStringAsync("/admin/reports"));
        Assert.DoesNotContain(zone, await (await SignedIn("admin", "user02_demo")).GetStringAsync("/admin/reports"));
    }

    [SqlFact]
    public async Task AProductWithBadUnitsIsNotSaved()
    {
        var name = "QA " + Guid.NewGuid().ToString("N")[..8];
        var client = await SignedIn("partner", "partner_demo");
        var response = await Submit(client, "/partner/manage", "/partner/manage", ("action", "product"), ("name", name), ("category", "QA"), ("price", "5"), ("units", "ten"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Enter a whole number of units, zero or more.", await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(name, await client.GetStringAsync("/partner/manage"));
    }
}

public class BackgroundAndLanguageBugTests
{
    [Fact]
    public async Task TheOrderWorkerSurvivesAnyDatabaseFailure()
    {
        // An invalid connection string throws ArgumentException, not SqlException.
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Marketplace"] = "not a connection" }).Build();
        using var worker = new OrderWorker(new Database(settings), settings, NullLogger<OrderWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        await Task.Delay(300);
        Assert.False(worker.ExecuteTask!.IsFaulted);
        await worker.StopAsync(CancellationToken.None);
    }

    [Theory]
    [InlineData("<strong>12.5% off</strong>", "<strong>خصم 12.5%</strong>")]
    [InlineData("<p>Only 4 left</p>", "<p>متبقي 4 فقط</p>")]
    [InlineData("<p>Hours 09:00 to 21:00</p>", "<p>من 09:00 إلى 21:00</p>")]
    [InlineData("<form data-confirm='Cancel order 9? This cannot be undone. EGP 60.00 will be refunded. It will be added to your wallet balance.'>",
        "<form data-confirm='إلغاء الطلب 9؟ لا يمكن التراجع عن ذلك. المبلغ المسترد 60.00 ج.م. يُضاف المبلغ إلى رصيد محفظتك.'>")]
    [InlineData("<p>If you cancel, you get back <strong>", "<p>إذا ألغيت الطلب، تسترد <strong>")]
    [InlineData("<text x='1'>Garden City</text>", "<text x='1'>Garden City</text>")]
    [InlineData("<body data-live-text='Orders changed.' data-live-button='Refresh'>", null)]
    [InlineData("<g aria-label='Maadi: 1 open, 0 waiting, 1 rider, Covered'>", null)]
    public void TheseTextsAreTranslated(string english, string? arabic)
    {
        var result = Localizer.Translate(english);
        if (arabic is not null) Assert.Equal(arabic, result);
        else Assert.DoesNotMatch("Orders|Refresh|open|rider|Covered", result);
    }
}
