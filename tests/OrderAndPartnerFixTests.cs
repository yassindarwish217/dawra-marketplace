using Marketplace;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;
using static Marketplace.Database;

namespace Dawra.Tests;

// Regression tests for bugs 6 to 10 in MASTER_GOAL.md.
public class ReturnAndClockTests
{
    [Theory]
    [InlineData("/shop/cart", "/shop/cart")]
    [InlineData("/customer/orders?page=2", "/customer/orders?page=2")]
    [InlineData("//evil.example", null)]
    [InlineData("/\\evil.example", null)]
    [InlineData("https://evil.example", null)]
    [InlineData("", null)]
    public void LoginOnlyReturnsToPathsOnThisSite(string input, string? expected) =>
        Assert.Equal(expected, Accounts.LocalReturn(input));

    [Fact]
    public void TodayIsTheDateInCairo()
    {
        var cairo = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo"));
        Assert.Equal(DateOnly.FromDateTime(cairo), Clock.Today);
    }
}

public class SqlCartAndRefundTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly Database db = new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["ConnectionStrings:Marketplace"] = SqlDatabase.Connection }).Build());

    private async Task<int> One(string sql, params SqlParameter[] p) =>
        Convert.ToInt32((await db.QueryAsync(sql, Ct, p)).Single().Values.Single());

    // A new customer in Maadi with product 1 in an active cart.
    private async Task<(int Customer, int Cart)> CustomerWithCart(int quantity = 1)
    {
        var name = "qa" + Guid.NewGuid().ToString("N")[..16];
        Assert.Equal(0, await db.ExecuteAsync("dbo.Customer_Register", Ct, Text("@first_name", "Qa", 30), Text("@middle_name", null, 30),
            Text("@last_name", "Shopper", 30), Text("@username", name, 30), Text("@password_hash", new string('x', 84), 256),
            Text("@email", name + "@example.test", 100), Text("@phone", null, 11), Date("@dob", null)));
        int customer = await One("SELECT user_id FROM dbo.Users WHERE username=@n", Text("@n", name, 30));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Add_Customer_Address", Ct, Int("@customer_id", customer),
            Text("@description", "1 Road 9", 150), Int("@zone_id", 1)));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Create_Cart", Ct, Int("@customer_id", customer)));
        int cart = await One("SELECT cart_id FROM dbo.Cart WHERE customer_id=@id", Int("@id", customer));
        await db.QueryAsync("UPDATE dbo.Product SET stock = stock + 10 WHERE product_id = 1; SELECT 1 AS done", Ct);
        Assert.Equal(0, await db.ExecuteAsync("dbo.Add_To_Cart", Ct, Int("@cart_id", cart), Int("@product_id", 1),
            Int("@quantity", quantity), Text("@notes", null, 255)));
        return (customer, cart);
    }

    [SqlFact]
    public async Task CartQuantityCanBeChangedAndCleared()
    {
        var (_, cart) = await CustomerWithCart();
        Task<int> Set(int q) => db.ExecuteAsync("dbo.Set_Cart_Quantity", Ct, Int("@cart_id", cart), Int("@product_id", 1), Int("@quantity", q));
        Assert.Equal(0, await Set(3));
        Assert.Equal(3, await One("SELECT quantity FROM dbo.CartItem WHERE cart_id=@c AND product_id=1", Int("@c", cart)));
        Assert.Equal(-6, await Set(11));
        Assert.Equal(0, await Set(0));
        Assert.Equal(0, await One("SELECT COUNT(*) FROM dbo.CartItem WHERE cart_id=@c", Int("@c", cart)));
    }

    [SqlFact]
    public async Task BlacklistingRefundsOpenCardOrdersToTheWallet()
    {
        var (customer, cart) = await CustomerWithCart(2);
        Assert.Equal(0, await db.ExecuteAsync("dbo.Add_Card", Ct, Int("@customer_id", customer), Text("@card_no", "5555555555554444", 16, true),
            Text("@card_holder_name", "Qa Shopper", 100), Date("@expiration_date", Clock.Today.AddYears(1))));
        int card = await One("SELECT card_id FROM dbo.Card WHERE customer_id=@id", Int("@id", customer));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Checkout_Cart", Ct, Int("@cart_id", cart), Flow.Id("@voucher_id", null),
            Text("@payment_method", "Card", 20), Flow.Id("@card_id", card)));
        int order = await One("SELECT order_id FROM dbo.Orders WHERE cart_id=@c", Int("@c", cart));
        var paid = Convert.ToDecimal((await db.QueryAsync("SELECT amount FROM dbo.Payment WHERE order_id=@o", Ct, Int("@o", order))).Single()["amount"]);

        Assert.Equal(0, await db.ExecuteAsync("dbo.Blacklist_Customer", Ct, Int("@customer_id", customer), Int("@admin_id", 1), Text("@reason", "QA", 255)));

        var after = (await db.QueryAsync("""
            SELECT o.status, p.refunded_amount, c.wallet_balance FROM dbo.Orders o
            JOIN dbo.Payment p ON p.order_id = o.order_id JOIN dbo.Customer c ON c.customer_id = @id
            WHERE o.order_id = @o
            """, Ct, Int("@id", customer), Int("@o", order))).Single();
        Assert.Equal("Cancelled", after.Text("status"));
        Assert.Equal(paid, Convert.ToDecimal(after["refunded_amount"]));
        Assert.Equal(paid, Convert.ToDecimal(after["wallet_balance"]));
    }

    [SqlFact]
    public async Task OrdersNoStoreAcceptsAreCancelledAndRefunded()
    {
        var (_, cart) = await CustomerWithCart();
        Assert.Equal(0, await db.ExecuteAsync("dbo.Checkout_Cart", Ct, Int("@cart_id", cart), Flow.Id("@voucher_id", null),
            Text("@payment_method", "Cash", 20), Flow.Id("@card_id", null)));
        var result = (await db.QueryAsync("""
            SET XACT_ABORT ON;
            BEGIN TRAN;
            DECLARE @part INT = (SELECT s.suborder_id FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id = s.order_id WHERE o.cart_id = @cart);
            DECLARE @order INT = (SELECT order_id FROM dbo.SubOrder WHERE suborder_id = @part);
            DECLARE @refunded DECIMAL(10,2) = (SELECT refunded_amount FROM dbo.Payment WHERE order_id = @order);
            UPDATE dbo.Orders SET order_date = DATEADD(MINUTE, -45, GETDATE()) WHERE order_id = @order;
            EXEC dbo.Auto_Cancel_Stale 20;
            SELECT @part AS part,
                   (SELECT status FROM dbo.SubOrder WHERE suborder_id = @part) AS status,
                   (SELECT refunded_amount FROM dbo.Payment WHERE order_id = @order) - @refunded AS refunded;
            ROLLBACK;
            """, Ct, Int("@cart", cart))).Single();
        Assert.Equal("Cancelled", result.Text("status"));
        Assert.True(Convert.ToDecimal(result["refunded"]) > 0);
    }

    [SqlFact]
    public async Task PartnersCanRemovePhonesAndClearTheirWebsite()
    {
        var business = (await db.QueryAsync("SELECT TOP 1 business_id, link_website FROM dbo.Business WHERE partner_id = 4", Ct)).Single();
        int id = business.Number("business_id");
        var phones = (await db.QueryAsync("SELECT phone FROM dbo.Business_Phone WHERE business_id=@b", Ct, Int("@b", id)))
            .Select(r => r.Text("phone")).ToList();
        try
        {
            Task<int> Info(string? phone, string? site) => db.ExecuteAsync("dbo.Update_Business_Info", Ct, Int("@business_id", id),
                Flow.Time("@opening_hour", null), Flow.Time("@closing_hour", null), Text("@phone", phone, 11, true), Text("@link_website", site, 255));
            Task<int> Remove(string phone) => db.ExecuteAsync("dbo.Remove_Business_Phone", Ct, Int("@business_id", id), Text("@phone", phone, 11, true));

            Assert.Equal(0, await Info("01099990000", "https://example.test"));
            Assert.Equal(0, await Info(null, null));
            Assert.Null((await db.QueryAsync("SELECT link_website FROM dbo.Business WHERE business_id=@b", Ct, Int("@b", id))).Single()["link_website"]);

            Assert.Equal(0, await Remove("01099990000"));
            Assert.Equal(0, await db.ExecuteAsync("dbo.Add_Business_Phone", Ct, Int("@business_id", id), Text("@phone", "01099990000", 11, true)));
            Assert.Equal(-2, await db.ExecuteAsync("dbo.Add_Business_Phone", Ct, Int("@business_id", id), Text("@phone", "01099990000", 11, true)));
            Assert.Equal(0, await Remove("01099990000"));
            Assert.Equal(-1, await Remove("01099990000"));
            foreach (var phone in phones.Skip(1)) Assert.Equal(0, await Remove(phone));
            Assert.Equal(-4, await Remove(phones[0]));
        }
        finally
        {
            foreach (var phone in phones)
                await db.QueryAsync("""
                    IF NOT EXISTS (SELECT 1 FROM dbo.Business_Phone WHERE business_id=@b AND phone=@p)
                        INSERT dbo.Business_Phone (business_id, phone) VALUES (@b, @p);
                    SELECT 1 AS done
                    """, Ct, Int("@b", id), Text("@p", phone, 11, true));
            await db.QueryAsync("UPDATE dbo.Business SET link_website = @w WHERE business_id = @b; SELECT 1 AS done", Ct,
                Text("@w", business.Text("link_website"), 255), Int("@b", id));
        }
    }
}

public class SqlBackendTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly Database db = new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["ConnectionStrings:Marketplace"] = SqlDatabase.Connection }).Build());

    [SqlFact]
    public async Task AdminActionsAreAudited()
    {
        long before = Convert.ToInt64((await db.QueryAsync("SELECT ISNULL(MAX(audit_id), 0) AS id FROM dbo.AdminAudit", Ct)).Single()["id"]);
        var name = "QA zone " + Guid.NewGuid().ToString("N")[..8];
        int code = await db.ExecuteAsync("dbo.Create_Zone", Ct, Text("@zone_name", name, 50), Flow.Money("@delivery_fee", 25m), Int("@super_admin_id", 1));
        var rows = await db.QueryAsync("SELECT action, details FROM dbo.AdminAudit WHERE audit_id > @b", Ct,
            new SqlParameter("@b", System.Data.SqlDbType.BigInt) { Value = before });
        Assert.Equal(0, code);
        Assert.Contains(rows, r => r.Text("action") == "Create_Zone" && r.Text("details").Contains(name));
    }

    [SqlFact]
    public async Task OrderChangesAreRecordedAsEvents()
    {
        var part = (await db.QueryAsync("SELECT TOP 1 suborder_id, order_id, status FROM dbo.SubOrder ORDER BY suborder_id", Ct)).Single();
        long before = Convert.ToInt64((await db.QueryAsync("SELECT ISNULL(MAX(event_id), 0) AS id FROM dbo.OrderEvent", Ct)).Single()["id"]);
        var counted = await db.QueryAsync("""
            BEGIN TRAN;
            UPDATE dbo.SubOrder SET status = 'Cancelled' WHERE suborder_id = @p AND status <> 'Cancelled';
            SELECT COUNT(*) AS n FROM dbo.OrderEvent WHERE event_id > @b AND suborder_id = @p AND status = 'Cancelled';
            ROLLBACK;
            """, Ct, Int("@p", part.Number("suborder_id")), new SqlParameter("@b", System.Data.SqlDbType.BigInt) { Value = before });
        if (part.Text("status") != "Cancelled") Assert.Equal(1, counted.Single().Number("n"));
        var timeline = await db.QueryAsync("SELECT * FROM dbo.h_OrderTimeline(@o)", Ct, Int("@o", part.Number("order_id")));
        Assert.Contains(timeline, e => e.Text("status") == "Placed");
    }
}

public class CredentialCleanupTests
{
    [Theory]
    [InlineData("‏customer_demo‎ ", "customer_demo")]
    [InlineData(" DawraDemo123!‬", "DawraDemo123!")]
    [InlineData("⁧rider_demo⁩", "rider_demo")]
    public void PastedCredentialsLoseInvisibleMarks(string pasted, string expected) =>
        Assert.Equal(expected, Accounts.Clean(pasted));
}
