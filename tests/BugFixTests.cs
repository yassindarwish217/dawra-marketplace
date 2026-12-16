using Marketplace;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static Marketplace.Database;

namespace Dawra.Tests;

// One regression test per bug in MASTER_GOAL.md. Each failed on v1-original.
public class MessageTests
{
    [Theory]
    [InlineData(-11, "payment limit")]
    [InlineData(-10, "changed after you reviewed")]
    [InlineData(-7, "payment cannot be made")]
    public void EveryCheckoutErrorCodeIsShown(int code, string expected)
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString($"?result={code}&about=checkout");
        Assert.Contains(expected, Flow.Message(context, ("placed", "Order placed.")));
    }
}

public class SqlBugFixTests
{
    private const string Password = "DawraDemo123!";
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly Database db = new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["ConnectionStrings:Marketplace"] = SqlDatabase.Connection }).Build());
    private readonly AccountAccess access;

    public SqlBugFixTests() => access = new AccountAccess(db, new PasswordHasher<string>(), NullLogger<AccountAccess>.Instance);

    private async Task<int> NewCustomer(string first = "Mona", string last = "Ali")
    {
        var name = "qa" + Guid.NewGuid().ToString("N")[..16];
        Assert.Equal(0, await db.ExecuteAsync("dbo.Customer_Register", Ct,
            Text("@first_name", first, 30), Text("@middle_name", null, 30), Text("@last_name", last, 30),
            Text("@username", name, 30), Text("@password_hash", access.Hash(name, Password), 256),
            Text("@email", name + "@example.test", 100), Text("@phone", null, 11), Date("@dob", null)));
        return (await db.QueryAsync("SELECT user_id FROM dbo.Users WHERE username=@n", Ct, Text("@n", name, 30))).Single().Number("user_id");
    }

    [SqlFact]
    public async Task ArabicNamesAndAddressesAreStoredExactly()
    {
        int customer = await NewCustomer("يوسف", "درويش");
        Assert.Equal(0, await db.ExecuteAsync("dbo.Add_Customer_Address", Ct, Int("@customer_id", customer),
            Text("@description", "شارع ٩، المعادي", 150), Int("@zone_id", 1)));
        var row = (await db.QueryAsync("""
            SELECT u.first_name, u.last_name, a.description FROM dbo.Users u
            JOIN dbo.Address a ON a.customer_id = u.user_id WHERE u.user_id = @id
            """, Ct, Int("@id", customer))).Single();
        Assert.Equal("يوسف", row.Text("first_name"));
        Assert.Equal("درويش", row.Text("last_name"));
        Assert.Equal("شارع ٩، المعادي", row.Text("description"));
    }

    [SqlFact]
    public async Task CardsKeepOnlyBrandAndLastFourDigits()
    {
        int customer = await NewCustomer();
        Task<int> Add() => db.ExecuteAsync("dbo.Add_Card", Ct, Int("@customer_id", customer), Text("@card_no", "4111111111111111", 16, true),
            Text("@card_holder_name", "Mona Ali", 100), Date("@expiration_date", DateOnly.FromDateTime(DateTime.Today.AddYears(2))));
        Assert.Equal(0, await Add());
        Assert.Equal(-2, await Add());
        var columns = await db.QueryAsync("SELECT name FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Card')", Ct);
        Assert.DoesNotContain(columns, c => c.Text("name") == "card_no");
        var card = (await db.QueryAsync("SELECT * FROM dbo.h_MyCards(@id)", Ct, Int("@id", customer))).Single();
        Assert.Equal("1111", card.Text("last_four_digits"));
        Assert.Equal("Visa", card.Text("brand"));
        var stored = await db.QueryAsync("SELECT * FROM dbo.Card WHERE customer_id = @id", Ct, Int("@id", customer));
        Assert.DoesNotContain(stored.Single().Values, value => Convert.ToString(value)?.Contains("4111111111111111") == true);
    }

    [SqlFact]
    public async Task CustomersCanOrderAndStoresCanAcceptWhileNoRiderIsOnline()
    {
        var riders = await db.QueryAsync("SELECT rider_id, is_available FROM dbo.Rider WHERE zone_id = 1", Ct);
        try
        {
            await db.QueryAsync("UPDATE dbo.Rider SET is_available = 0 WHERE zone_id = 1; SELECT 1 AS done", Ct);
            int customer = await NewCustomer();
            Assert.Equal(0, await db.ExecuteAsync("dbo.Add_Customer_Address", Ct, Int("@customer_id", customer), Text("@description", "7 Road 9", 150), Int("@zone_id", 1)));
            Assert.Equal(0, await db.ExecuteAsync("dbo.Create_Cart", Ct, Int("@customer_id", customer)));
            int cart = (await db.QueryAsync("SELECT cart_id FROM dbo.Cart WHERE customer_id=@id", Ct, Int("@id", customer))).Single().Number("cart_id");
            await db.QueryAsync("UPDATE dbo.Product SET stock = stock + 1 WHERE product_id = 1; SELECT 1 AS done", Ct);
            Assert.Equal(0, await db.ExecuteAsync("dbo.Add_To_Cart", Ct, Int("@cart_id", cart), Int("@product_id", 1), Int("@quantity", 1), Text("@notes", null, 255)));
            Assert.Equal(0, await db.ExecuteAsync("dbo.Checkout_Cart", Ct, Int("@cart_id", cart), Flow.Id("@voucher_id", null),
                Text("@payment_method", "Cash", 20), Flow.Id("@card_id", null)));
            int part = (await db.QueryAsync("SELECT s.suborder_id FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id = s.order_id WHERE o.cart_id = @c", Ct, Int("@c", cart))).Single().Number("suborder_id");
            Assert.Equal(0, await db.ExecuteAsync("dbo.Accept_SubOrder", Ct, Int("@suborder_id", part), Int("@partner_id", 4)));
            Assert.Equal("Accepted", (await db.QueryAsync("SELECT status FROM dbo.SubOrder WHERE suborder_id=@p", Ct, Int("@p", part))).Single().Text("status"));

            // A free rider going online is dispatched to the waiting part.
            int rider = riders.First().Number("rider_id");
            Assert.Equal(0, await db.ExecuteAsync("dbo.Set_Rider_Availability", Ct, Int("@rider_id", rider), Flag("@is_available", true)));
            var waiting = await db.QueryAsync("SELECT status FROM dbo.SubOrder WHERE suborder_id=@p", Ct, Int("@p", part));
            var free = await db.QueryAsync("""
                SELECT COUNT(*) AS live FROM dbo.Delivery d JOIN dbo.SubOrder s ON s.suborder_id = d.suborder_id
                WHERE d.rider_id = @r AND s.status IN ('Assigned','Picked Up')
                """, Ct, Int("@r", rider));
            Assert.True(waiting.Single().Text("status") == "Assigned" || free.Single().Number("live") >= 3,
                "A rider with room for another delivery should have been assigned.");
            Assert.Equal(0, await db.ExecuteAsync("dbo.Cancel_Order", Ct, Int("@order_id",
                (await db.QueryAsync("SELECT order_id FROM dbo.Orders WHERE cart_id=@c", Ct, Int("@c", cart))).Single().Number("order_id"))));
        }
        finally
        {
            foreach (var r in riders)
                await db.QueryAsync("UPDATE dbo.Rider SET is_available = @a WHERE rider_id = @r; SELECT 1 AS done", Ct,
                    Flag("@a", r.Flag("is_available")), Int("@r", r.Number("rider_id")));
        }
    }
}
