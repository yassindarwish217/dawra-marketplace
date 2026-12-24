using System.Net;
using System.Text.RegularExpressions;
using Marketplace;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Dawra.Tests;

// The demo restaurants, their photos and Arabic names, and searching for them in both languages.
public class RestaurantTests(DawraApp app, FreshDemo fresh) : IClassFixture<DawraApp>, IClassFixture<FreshDemo>
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static Task<List<string>> List(string sql, string? connection = null) => FreshDemo.List(sql, connection ?? SqlDatabase.Connection!);

    private async Task<HttpClient> Shopper()
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = WebUtility.HtmlDecode(Regex.Match(await client.GetStringAsync("/login/customer"), "name='__RequestVerificationToken' value='([^']+)'").Groups[1].Value);
        var response = await client.PostAsync("/login/customer", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["username"] = "customer_demo", ["password"] = "DawraDemo123!", ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    [SqlFact]
    public async Task EveryAreaHasFourOpenRestaurantsWithFullMenus()
    {
        var stores = await List("""
            SELECT z.zone_name, b.name, COUNT(p.product_id) FROM dbo.Business b JOIN dbo.Restaurant r ON r.business_id = b.business_id
            JOIN dbo.Zone z ON z.zone_id = b.zone_id JOIN dbo.Product p ON p.business_id = b.business_id
            WHERE b.status = 'Active' GROUP BY z.zone_name, b.name
            """, fresh.Connection);
        Assert.Equal(16, stores.Count);
        Assert.All(stores.GroupBy(s => s.Split('|')[0]), zone => Assert.Equal(4, zone.Count()));
        Assert.All(stores, store => Assert.True(int.Parse(store.Split('|')[2]) >= 8, store));
        Assert.Empty(await List("SELECT zone_name FROM dbo.Zone z WHERE (SELECT COUNT(*) FROM dbo.Rider r WHERE r.zone_id = z.zone_id) < 2", fresh.Connection));
    }

    [SqlFact]
    public async Task EveryDemoStoreAndDishHasItsOwnPhotoAndArabicName()
    {
        var rows = await List("""
            SELECT name, COALESCE(name_ar, ''), COALESCE(image, '') FROM dbo.Business
            UNION ALL SELECT name, COALESCE(name_ar, ''), COALESCE(image, '') FROM dbo.Product
            """, fresh.Connection);
        Assert.Equal(20 + 148, rows.Count);
        var client = app.CreateClient();
        foreach (var row in rows)
        {
            var (name, arabic, image) = row.Split('|') is [var n, var a, var i] ? (n, a, i) : default;
            Assert.True(arabic.Any(c => c is >= '\u0600' and <= '\u06FF'), $"{name} has no Arabic name");
            Assert.True(image.Length > 0, $"{name} has no photo");
        }
        foreach (var image in rows.Select(r => r.Split('|')[2]).Distinct())
            Assert.Equal("image/jpeg", (await client.GetAsync("/images/" + image)).Content.Headers.ContentType?.MediaType);
    }

    [SqlTheory]
    [InlineData("shawarma", "Sham Corner")]
    [InlineData("Korba", "Korba Feteer")]
    [InlineData("شاورما", "Sham Corner")]
    [InlineData("كشك الفول", "Koshk El Foul")]
    [InlineData("كنافه", "Sokkar Sweets")]   // written with ه in place of ة
    [InlineData("ام علي", "Sokkar Sweets")]  // written without the hamza
    [InlineData("مأكولات بحرية", "Bahr Grill")] // a food type, stored in English
    public async Task SearchFindsStoresInBothLanguages(string words, string store)
    {
        var id = (await List($"SELECT business_id FROM dbo.Business WHERE name = '{store}'")).Single();
        var client = await Shopper();
        foreach (var language in (string[])["en", "ar"])
        {
            await client.GetAsync("/lang/" + language);
            var html = await client.GetStringAsync("/shop?area=all&keyword=" + Uri.EscapeDataString(words));
            Assert.Contains($"/shop/business/{id}'", html);
            Assert.True(Regex.Count(html, "<article class='store-card") < 17, "The search did not narrow the list.");
        }
    }

    [SqlFact]
    public async Task ArabicPagesUseTheArabicNames()
    {
        var id = (await List("SELECT business_id FROM dbo.Business WHERE name = 'Sham Corner'")).Single();
        var client = await Shopper();
        var english = await client.GetStringAsync($"/shop/business/{id}");
        await client.GetAsync("/lang/ar");
        var arabic = await client.GetStringAsync($"/shop/business/{id}");
        Assert.DoesNotContain("Sham Corner", arabic);
        Assert.Contains("Sham Corner", english);
        Assert.Contains("/images/stores/sham-corner.jpg", arabic);
        Assert.DoesNotContain("no-photo", arabic);
    }

    // A demo database from before this version keeps its people, carts and orders, and gets the new stores once.
    [SqlFact]
    public async Task AnOlderDemoDatabaseGetsTheRestaurantsOnce()
    {
        var connection = FreshDemo.NewDatabase();
        var setup = ActivatorUtilities.CreateInstance<DatabaseSetup>(app.Services);
        const string people = "SELECT user_id, username, password_hash FROM dbo.Users WHERE user_id <= 24 ORDER BY user_id";
        const string shopping = "SELECT 'cart', cart_id, product_id, quantity FROM dbo.CartItem UNION ALL SELECT 'order', order_id, cart_id, CAST(total_amount AS int) FROM dbo.Orders ORDER BY 1, 2, 3";
        const string sizes = "SELECT (SELECT COUNT(*) FROM dbo.Users), (SELECT COUNT(*) FROM dbo.Business), (SELECT COUNT(*) FROM dbo.Product), (SELECT COUNT(*) FROM dbo.Rider)";
        try
        {
            await setup.RunAsync(connection, seedDemo: true, Ct);
            // Take the new demo rows out again to get the database of the last version.
            await List("""
                DELETE p FROM dbo.Product p WHERE p.product_id > 20;
                DECLARE @new TABLE (id INT); INSERT INTO @new SELECT business_id FROM dbo.Business WHERE business_id > 8;
                DELETE FROM dbo.Restaurant WHERE business_id IN (SELECT id FROM @new); DELETE FROM dbo.Business_Phone WHERE business_id IN (SELECT id FROM @new);
                DELETE FROM dbo.Business WHERE business_id IN (SELECT id FROM @new);
                DELETE FROM dbo.Partner WHERE partner_id > 24; DELETE FROM dbo.Rider WHERE rider_id > 24; DELETE FROM dbo.User_Phone WHERE user_id > 24; DELETE FROM dbo.Users WHERE user_id > 24;
                UPDATE dbo.Product SET image = NULL, name_ar = NULL, description_ar = NULL; UPDATE dbo.Business SET image = NULL, name_ar = NULL, description_ar = NULL;
                UPDATE dbo.Business SET name = 'Our Own Name' WHERE business_id = 2;
                DELETE FROM dbo.SchemaVersions WHERE script LIKE 'demo-%'; SELECT 1;
                """, connection);
            var (before, carts) = (await List(people, connection), await List(shopping, connection));
            Assert.Equal("24|8|20|5", (await List(sizes, connection)).Single());

            await setup.RunAsync(connection, seedDemo: false, Ct);
            Assert.Equal("24|8|20|5", (await List(sizes, connection)).Single());
            await setup.RunAsync(connection, seedDemo: true, Ct);
            var after = (await List(sizes, connection)).Single();
            Assert.StartsWith("40|20|", after);
            Assert.EndsWith("|9", after);
            await setup.RunAsync(connection, seedDemo: true, Ct);
            Assert.Equal(after, (await List(sizes, connection)).Single());

            Assert.Equal(before, await List(people, connection));
            Assert.Equal(carts, await List(shopping, connection));
            // A store its partner has renamed keeps that name and gets no wrong photo or extra dishes.
            Assert.Equal("Our Own Name|", (await List("SELECT name, name_ar FROM dbo.Business WHERE business_id = 2", connection)).Single());
        }
        finally
        {
            await FreshDemo.Drop(connection);
        }
    }
}

// A brand new demo database, made for these tests and dropped after them.
public sealed class FreshDemo : IAsyncLifetime
{
    public string Connection { get; } = SqlDatabase.Available ? NewDatabase() : "";

    public static string NewDatabase() => new SqlConnectionStringBuilder(SqlDatabase.Connection) { InitialCatalog = "DawraQA_Fresh" + Guid.NewGuid().ToString("N")[..8] }.ConnectionString;

    public async Task InitializeAsync()
    {
        if (!SqlDatabase.Available) return;
        using var app = new DawraApp();
        await ActivatorUtilities.CreateInstance<DatabaseSetup>(app.Services).RunAsync(Connection, seedDemo: true, CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        if (SqlDatabase.Available) await Drop(Connection);
    }

    public static async Task Drop(string connection)
    {
        SqlConnection.ClearAllPools();
        var name = new SqlConnectionStringBuilder(connection).InitialCatalog;
        if (!name.StartsWith("DawraQA_Fresh", StringComparison.Ordinal)) throw new InvalidOperationException("Only a fresh test database can be dropped.");
        await List($"IF DB_ID('{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END; SELECT 1",
            new SqlConnectionStringBuilder(connection) { InitialCatalog = "master" }.ConnectionString);
    }

    public static async Task<List<string>> List(string sql, string connection)
    {
        await using var db = new SqlConnection(connection);
        await db.OpenAsync();
        await using var command = new SqlCommand(sql, db);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync()) rows.Add(string.Join('|', Enumerable.Range(0, reader.FieldCount).Select(i => reader.GetValue(i).ToString())));
        return rows;
    }
}
