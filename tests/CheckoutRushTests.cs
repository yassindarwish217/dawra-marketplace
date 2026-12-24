using System.Net;
using System.Text.RegularExpressions;
using Marketplace;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using static Marketplace.Database;

namespace Dawra.Tests;

// Many customers buying the last items of one dish at the same moment.
public class CheckoutRushTests(DawraApp app) : IClassFixture<DawraApp>
{
    private const string Password = "DawraDemo123!";
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly Database db = new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["ConnectionStrings:Marketplace"] = SqlDatabase.Connection }).Build());

    private sealed record Buyer(string Name, int Cart);

    private async Task<int> NewProduct(int business, int stock) => (await db.QueryAsync("""
        INSERT INTO dbo.Product (name, description, category, price, discount_amount, stock, is_available, business_id)
        OUTPUT inserted.product_id VALUES (CONCAT('Rush dish ', NEWID()), 'Last items', 'Main Dishes', 50, 0, @stock, 1, @business)
        """, Ct, Int("@stock", stock), Int("@business", business))).Single().Number("product_id");

    // Each buyer has one of the dish in the cart. product picks the dish for each buyer.
    private async Task<Buyer[]> NewBuyers(int count, Func<int, int> product)
    {
        var access = new AccountAccess(db, new PasswordHasher<string>(), NullLogger<AccountAccess>.Instance);
        var hash = access.Hash("buyer", Password);
        var buyers = new Buyer[count];
        for (int i = 0; i < count; i++)
        {
            var name = "rush" + Guid.NewGuid().ToString("N")[..16];
            Assert.Equal(0, await db.ExecuteAsync("dbo.Customer_Register", Ct, Text("@first_name", "Mona", 30), Text("@middle_name", null, 30),
                Text("@last_name", "Ali", 30), Text("@username", name, 30), Text("@password_hash", hash, 256),
                Text("@email", name + "@example.test", 100), Text("@phone", null, 11), Date("@dob", null)));
            var customer = (await db.QueryAsync("SELECT user_id FROM dbo.Users WHERE username = @name", Ct, Text("@name", name, 30))).Single().Number("user_id");
            Assert.Equal(0, await db.ExecuteAsync("dbo.Add_Customer_Address", Ct, Int("@customer_id", customer), Text("@description", "12 Road 9", 150), Int("@zone_id", 1)));
            Assert.Equal(0, await db.ExecuteAsync("dbo.Create_Cart", Ct, Int("@customer_id", customer)));
            var cart = (await db.QueryAsync("SELECT cart_id FROM dbo.Cart WHERE customer_id = @id", Ct, Int("@id", customer))).Single().Number("cart_id");
            Assert.Equal(0, await db.ExecuteAsync("dbo.Add_To_Cart", Ct, Int("@cart_id", cart), Int("@product_id", product(i)), Int("@quantity", 1), Text("@notes", null, 255)));
            buyers[i] = new(name, cart);
        }
        return buyers;
    }

    private async Task<int> Stock(int product) =>
        (await db.QueryAsync("SELECT stock FROM dbo.Product WHERE product_id = @id", Ct, Int("@id", product))).Single().Number("stock");

    private async Task Hide(params int[] products)
    {
        foreach (var product in products)
            await db.QueryAsync("UPDATE dbo.Product SET is_available = 0 WHERE product_id = @id", Ct, Int("@id", product));
    }

    [SqlFact]
    public async Task FiftyBuyersOfTenItemsGiveTenOrdersAndNoErrors()
    {
        int product = await NewProduct(1, 10);
        var buyers = await NewBuyers(50, _ => product);
        try
        {
            var codes = await Task.WhenAll(buyers.Select(buyer => Task.Run(() => db.ExecuteAsync("dbo.Checkout_Cart", Ct,
                Int("@cart_id", buyer.Cart), Flow.Id("@voucher_id", null), Text("@payment_method", "Cash", 20), Flow.Id("@card_id", null)))));
            Assert.Equal(10, codes.Count(code => code == 0));
            Assert.Equal(40, codes.Count(code => code == -6));
            Assert.Equal(0, await Stock(product));
        }
        finally { await Hide(product); }
    }

    [SqlFact]
    public async Task BuyersOfDifferentDishesInTheSameAreaAllSucceed()
    {
        int first = await NewProduct(1, 100), second = await NewProduct(2, 100);
        var buyers = await NewBuyers(40, i => i % 2 == 0 ? first : second);
        try
        {
            var codes = await Task.WhenAll(buyers.Select(buyer => Task.Run(() => db.ExecuteAsync("dbo.Checkout_Cart", Ct,
                Int("@cart_id", buyer.Cart), Flow.Id("@voucher_id", null), Text("@payment_method", "Cash", 20), Flow.Id("@card_id", null)))));
            Assert.All(codes, code => Assert.Equal(0, code));
            Assert.Equal(80, await Stock(first));
            Assert.Equal(80, await Stock(second));
        }
        finally { await Hide(first, second); }
    }

    [SqlFact]
    public async Task FiftyBuyersOnTheSiteSeeAnOrderOrAClearMessage()
    {
        int product = await NewProduct(1, 10);
        var buyers = await NewBuyers(50, _ => product);
        try
        {
            var clients = new List<HttpClient>();
            foreach (var buyer in buyers) clients.Add(await SignedIn(buyer.Name));
            // Everyone reaches the last page first, then all press Place order together.
            var quotes = await Task.WhenAll(clients.Select(async client =>
            {
                var cart = await client.GetStringAsync("/shop/cart");
                var review = await client.PostAsync("/shop/checkout/review", Form(("__RequestVerificationToken", Field(cart, "__RequestVerificationToken")), ("method", "Cash")));
                var page = await review.Content.ReadAsStringAsync();
                return Form(("__RequestVerificationToken", Field(page, "__RequestVerificationToken")), ("quote", Field(page, "quote")));
            }));
            var answers = await Task.WhenAll(clients.Zip(quotes, (client, quote) => Task.Run(() => client.PostAsync("/shop/checkout/place", quote))));
            Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode));
            var pages = answers.Select(answer => answer.Headers.Location!.ToString()).ToArray();
            Assert.Equal(10, pages.Count(page => page.StartsWith("/shop/orders", StringComparison.Ordinal)));
            Assert.Equal(40, pages.Count(page => page.StartsWith("/shop/cart", StringComparison.Ordinal)));
            Assert.Equal(0, await Stock(product));

            int late = Array.FindIndex(pages, page => page.StartsWith("/shop/cart", StringComparison.Ordinal));
            Assert.Contains("notice error", await clients[late].GetStringAsync(pages[late]));
        }
        finally { await Hide(product); }
    }

    // A ready session cookie, because the sign-in form allows only a few tries a minute from one address.
    private async Task<HttpClient> SignedIn(string name)
    {
        using var scope = app.Services.CreateScope();
        var principal = await scope.ServiceProvider.GetRequiredService<AccountAccess>().AuthenticateAsync(name, Password, "Customer", Ct);
        Assert.NotNull(principal);
        var options = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var ticket = new AuthenticationTicket(principal, new AuthenticationProperties
            { IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) }, CookieAuthenticationDefaults.AuthenticationScheme);
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
        return client;
    }

    private static FormUrlEncodedContent Form(params (string Key, string Value)[] fields) =>
        new(fields.Select(field => KeyValuePair.Create(field.Key, field.Value)));

    private static string Field(string html, string name) =>
        WebUtility.HtmlDecode(Regex.Match(html, $"name=['\"]{name}['\"][^>]*value=['\"]([^'\"]*)['\"]").Groups[1].Value);
}
