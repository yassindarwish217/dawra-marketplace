using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using Marketplace;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;
using static Marketplace.Database;

namespace Dawra.Tests;

public class PhotoAndChartTests
{
    // The parts of a JPEG that matter here: size marks, camera details with a place, a comment, and the picture itself.
    internal static byte[] Jpeg(string place = "GPS 30.0444 31.2357")
    {
        static byte[] Part(byte marker, string text) => [0xFF, marker, 0, (byte)(text.Length + 2), .. Encoding.ASCII.GetBytes(text)];
        return [0xFF, 0xD8, .. Part(0xE0, "JFIF"), .. Part(0xE1, "Exif " + place), .. Part(0xFE, "My phone"), 0xFF, 0xDA, 0, 2, 7, 8, 9, 0xFF, 0xD9];
    }

    [Fact]
    public void PhotosLoseWhereAndWithWhatTheyWereTaken()
    {
        var clean = Encoding.Latin1.GetString(Photos.WithoutDetails(Jpeg())!);
        Assert.Contains("JFIF", clean);
        Assert.DoesNotContain("GPS", clean);
        Assert.DoesNotContain("My phone", clean);
        Assert.EndsWith("\a\b\t\u00FF\u00D9", clean);
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE1, 0xFF, 0xFF, 1 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 2 })]
    public void OtherFilesAreNotPhotos(byte[] file) => Assert.Null(Photos.WithoutDetails(file));

    [Theory]
    [InlineData("2026-12-01", "2026-12-24", "Sales by day", 24)]
    [InlineData("2026-10-01", "2026-12-24", "Sales by week", 13)]
    [InlineData("2026-01-15", "2026-12-24", "Sales by month", 12)]
    public void LongPeriodsAreAddedUp(string from, string to, string title, int columns)
    {
        var chart = Charts.Columns("Sales", DateOnly.Parse(from), DateOnly.Parse(to), new Dictionary<DateOnly, decimal> { [DateOnly.Parse(to)] = 1200, [DateOnly.Parse(to).AddDays(-1)] = 300 });
        Assert.Contains($"<h2>{title}</h2>", chart);
        Assert.Equal(columns, Regex.Count(chart, "<li "));
        Assert.Contains(columns == 24 ? "EGP 1,200.00" : "EGP 1,500.00", chart);
    }

    [Fact]
    public void APeriodOfManyYearsStartsAtTheFirstSale() =>
        Assert.Equal(3, Regex.Count(Charts.Columns("Sales", DateOnly.MinValue, DateOnly.MaxValue,
            new Dictionary<DateOnly, decimal> { [new(2026, 10, 30)] = 50, [new(2026, 12, 2)] = 70 }), "<li "));

    [Fact]
    public void WhatPeopleTypedIsNotTranslatedInsideATextBox() =>
        Assert.Equal("<label>القائمة<textarea>Menu</textarea></label>", Localizer.Translate("<label>Menu<textarea>Menu</textarea></label>"));

    [Theory]
    [InlineData("حلويات", "Desserts")]
    [InlineData("Desserts", "Desserts")]
    [InlineData("عروض رمضان", "عروض رمضان")]
    public void AnArabicSectionNameJoinsTheSameSection(string typed, string saved) =>
        Assert.Equal(saved, Localizer.English(typed, ["Main Dishes", "Desserts"]));
}

// The partner and rider pages over HTTP, like a browser.
public class PartnerPageTests(DawraApp app) : IClassFixture<DawraApp>
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly Database db = new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["ConnectionStrings:Marketplace"] = SqlDatabase.Connection }).Build());

    private async Task<HttpClient> SignedIn(string role, string username, bool arabic = false)
    {
        var client = await app.SignedInAsync(role, username);
        if (arabic) await client.GetAsync("/lang/ar");
        return client;
    }

    private static async Task<HttpResponseMessage> Send(HttpClient client, string page, string action, byte[]? photo, params (string Key, string Value)[] fields)
    {
        var token = WebUtility.HtmlDecode(Regex.Match(await client.GetStringAsync(page), "name='__RequestVerificationToken' value='([^']+)'").Groups[1].Value);
        var form = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } };
        foreach (var (key, value) in fields) form.Add(new StringContent(value), key);
        if (photo is not null)
        {
            var file = new ByteArrayContent(photo);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(file, "photo", "photo.jpg");
        }
        return await client.PostAsync(action, form);
    }

    private async Task<Row?> Product(string name) =>
        (await db.QueryAsync("SELECT * FROM dbo.Product WHERE name = @name", Ct, Text("@name", name, 100))).SingleOrDefault();

    private static (string, string)[] Dish(string name, string arabic, string price = "80", string discount = "", string section = "Desserts") =>
        [("action", "product"), ("name", name), ("name_ar", arabic), ("description", "Warm and sweet"), ("description_ar", "دافئ وحلو"),
         ("category", section), ("units", "12"), ("price", price), ("discount", discount)];

    [SqlFact]
    public async Task APartnerAddsADishWithAPhotoAndAnArabicName()
    {
        var name = "Qa " + Guid.NewGuid().ToString("N")[..12];
        var client = await SignedIn("partner", "partner_demo", arabic: true);
        var response = await Send(client, "/partner/manage/new", "/partner/manage", PhotoAndChartTests.Jpeg(), Dish(name, "أم علي " + name[^4..], discount: "10", section: "حلويات"));
        Assert.Equal("/partner/manage?result=saved", response.Headers.Location!.ToString());

        var product = (await Product(name))!;
        Assert.Equal("Desserts", product.Text("category"));
        Assert.Equal((80m, 10m, 12), ((decimal)product["price"]!, (decimal)product["discount_amount"]!, product.Number("stock")));
        Assert.Equal("دافئ وحلو", product.Text("description_ar"));
        Assert.Contains("أم علي " + name[^4..], await client.GetStringAsync("/partner/manage"));

        // Everyone can see the photo, without the place it was taken.
        var visitor = app.CreateClient();
        var photo = await visitor.GetAsync("/images/" + product.Text("image"));
        Assert.Equal("image/jpeg", photo.Content.Headers.ContentType!.MediaType);
        Assert.DoesNotContain("GPS", Encoding.Latin1.GetString(await photo.Content.ReadAsByteArrayAsync()));

        // A new photo replaces the old one, and saving without a photo keeps it.
        var page = $"/partner/manage/{product.Number("product_id")}";
        (string, string)[] same = [.. Dish(name, "أم علي"), ("product", product.Text("product_id"))];
        await Send(client, page, "/partner/manage", PhotoAndChartTests.Jpeg(), same);
        var second = (await Product(name))!.Text("image");
        Assert.NotEqual(product.Text("image"), second);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync("/images/" + product.Text("image"))).StatusCode);
        await Send(client, page, "/partner/manage", null, same);
        Assert.Equal(second, (await Product(name))!.Text("image"));
        Assert.Equal(12, (await Product(name))!.Number("stock"));
    }

    [SqlFact]
    public async Task ABadPhotoOrDiscountIsExplained()
    {
        var name = "Qa " + Guid.NewGuid().ToString("N")[..12];
        var client = await SignedIn("partner", "partner_demo");
        var refused = await Send(client, "/partner/manage/new", "/partner/manage", null, Dish(name, "", price: "80", discount: "50"));
        var page = await refused.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("The discount must be between 0 and 50% of the price.", page);
        // Everything that was typed is still in the form.
        Assert.Contains($"value='{name}'", page);
        Assert.Matches("name='discount'[^>]*value='50'", page);
        Assert.Null(await Product(name));

        var response = await Send(client, "/partner/manage/new", "/partner/manage", "not a photo"u8.ToArray(), Dish(name, ""));
        var product = (await Product(name))!;
        Assert.Equal("", product.Text("image"));
        Assert.StartsWith($"/partner/manage/{product.Number("product_id")}?", response.Headers.Location!.ToString());
        Assert.Contains("Choose a JPG photo smaller than 3 MB.", await client.GetStringAsync(response.Headers.Location));
    }

    [SqlFact]
    public async Task APartnerCannotTouchAnotherStore()
    {
        var other = (await db.QueryAsync("""
            SELECT TOP 1 p.product_id, p.name, p.image, p.price FROM dbo.Product p JOIN dbo.Business b ON b.business_id = p.business_id
            JOIN dbo.Users u ON u.user_id = b.partner_id WHERE u.username = 'partner_bahrgrill_demo'
            """, Ct)).Single();
        var client = await SignedIn("partner", "partner_demo");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/partner/manage/{other.Number("product_id")}")).StatusCode);
        var response = await Send(client, "/partner/manage/new", "/partner/manage", PhotoAndChartTests.Jpeg(), [.. Dish("Stolen", ""), ("product", other.Text("product_id"))]);
        Assert.Contains("result=-3", response.Headers.Location!.ToString());

        int partner = (await db.QueryAsync("SELECT user_id FROM dbo.Users WHERE username = 'partner_demo'", Ct)).Single().Number("user_id");
        Assert.Equal(-3, await db.ExecuteAsync("dbo.Set_Photo", Ct, Int("@partner_id", partner), Int("@product_id", other.Number("product_id")),
            new SqlParameter("@content", new byte[] { 1 })));
        var after = (await db.QueryAsync("SELECT name, image, price FROM dbo.Product WHERE product_id = @id", Ct, Int("@id", other.Number("product_id")))).Single();
        Assert.Equal((other.Text("name"), other.Text("image"), other["price"]), (after.Text("name"), after.Text("image"), after["price"]));
    }

    [SqlFact]
    public async Task TheStorePageSavesTextsInBothLanguages()
    {
        const string find = "SELECT b.* FROM dbo.Business b JOIN dbo.Users u ON u.user_id = b.partner_id WHERE u.username = 'partner_bahrgrill_demo'";
        var before = (await db.QueryAsync(find, Ct)).Single();
        var client = await SignedIn("partner", "partner_bahrgrill_demo");
        (string, string)[] Texts(string text, string arabic, string name) => [("action", "profile"), ("description", text), ("description_ar", arabic), ("name_ar", name),
            ("opening", ((TimeSpan)before["opening_hour"]!).ToString(@"hh\:mm")), ("closing", ((TimeSpan)before["closing_hour"]!).ToString(@"hh\:mm")), ("website", before.Text("link_website"))];
        try
        {
            var response = await Send(client, "/partner/store", "/partner/store", PhotoAndChartTests.Jpeg(), Texts("Fresh fish", "سمك طازج", "مشويات البحر"));
            Assert.Equal("/partner/store?result=saved", response.Headers.Location!.ToString());
            var saved = (await db.QueryAsync(find, Ct)).Single();
            Assert.Equal(("Fresh fish", "سمك طازج", "مشويات البحر"), (saved.Text("description"), saved.Text("description_ar"), saved.Text("name_ar")));
            Assert.StartsWith("uploads/", saved.Text("image"));
            Assert.Contains($"/images/{saved.Text("image")}", await client.GetStringAsync("/partner"));
        }
        finally
        {
            await Send(client, "/partner/store", "/partner/store", null, Texts(before.Text("description"), before.Text("description_ar"), before.Text("name_ar")));
            await db.QueryAsync("UPDATE dbo.Business SET image = @image WHERE business_id = @id; SELECT 1 AS done", Ct, Text("@image", before.Text("image"), 100), Int("@id", before.Number("business_id")));
        }
    }

    [SqlFact]
    public async Task ABusinessApplicationKeepsWhatWasTyped()
    {
        var name = "qa" + Guid.NewGuid().ToString("N")[..12];
        var visitor = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var created = await Send(visitor, "/register/partner", "/register/partner", null, ("first_name", "Qa"), ("last_name", "Partner"),
            ("username", name), ("password", "DawraDemo123!"), ("email", name + "@example.test"), ("phone", "01000000098"));
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var client = await SignedIn("partner", name);
        // The pharmacy type is missing.
        (string, string)[] form = [("action", "register"), ("type", "Pharmacy"), ("name", "Qa <Pharmacy>"), ("zone", "1"), ("opening", "09:30"), ("closing", "21:15"),
            ("minutes", "45"), ("phone", "01000000097"), ("description", "Open every day")];
        var response = await Send(client, "/partner/store", "/partner/store", null, form);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Check the application", page);
        foreach (var kept in new[] { "value='Pharmacy' required checked", "value='Qa &lt;Pharmacy&gt;'", "<option value='1' selected>", "value='09:30'", "value='21:15'", "value='45'", "value='01000000097'", ">Open every day</textarea>" })
            Assert.Contains(kept, page);

        response = await Send(client, "/partner/store", "/partner/store", null, [.. form, ("pharmacy", "Community")]);
        Assert.Equal("/partner/store?result=registered", response.Headers.Location!.ToString());
        Assert.Contains("Your store was sent for approval.", await client.GetStringAsync(response.Headers.Location));
        await db.QueryAsync("UPDATE dbo.Business SET status = 'Rejected' WHERE name = 'Qa <Pharmacy>'; SELECT 1 AS done", Ct);
    }

    [SqlTheory]
    [InlineData("partner", "partner_demo", "/partner", "الطلبات الجارية")]
    [InlineData("partner", "partner_demo", "/partner?orders=all", "الطلبات المنتهية")]
    [InlineData("partner", "partner_demo", "/partner/store", "حفظ المتجر")]
    [InlineData("partner", "partner_demo", "/partner/reports?from=2026-01-01&to=2026-12-31", "المبيعات حسب الشهر|لا يوجد شيء")]
    [InlineData("rider", "rider_demo", "/rider", "توصيلاتك")]
    [InlineData("rider", "rider_demo", "/rider/reports", "رحلاتك")]
    public async Task PagesOpenInArabic(string role, string user, string path, string text) =>
        Assert.Matches(text, await (await SignedIn(role, user, arabic: true)).GetStringAsync(path));

    [SqlFact]
    public async Task ReportsExplainWrongDates()
    {
        var client = await SignedIn("rider", "rider_demo");
        var response = await client.GetAsync("/rider/reports?from=2026-12-24&to=2026-12-01");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Choose valid dates", await response.Content.ReadAsStringAsync());
    }
}
