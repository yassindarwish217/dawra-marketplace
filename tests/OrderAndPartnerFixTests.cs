using Marketplace;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;
using static Marketplace.Database;

namespace Dawra.Tests;

// Regression tests for the order and partner bugs found in review.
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
    public async Task AQuantityCanGoDownWhileStockIsShort()
    {
        var (_, cart) = await CustomerWithCart(5);
        int stock = await One("SELECT stock FROM dbo.Product WHERE product_id = 1");
        Task<int> Set(int q) => db.ExecuteAsync("dbo.Set_Cart_Quantity", Ct, Int("@cart_id", cart), Int("@product_id", 1), Int("@quantity", q));
        try
        {
            await db.QueryAsync("UPDATE dbo.Product SET stock = 2 WHERE product_id = 1; SELECT 1 AS done", Ct);
            Assert.Equal(-7, await Set(6));
            Assert.Equal(-7, await Set(5));
            Assert.Equal(0, await Set(4));
            Assert.Equal(0, await Set(2));
            Assert.Equal(-7, await Set(3));
        }
        finally
        {
            await db.QueryAsync("UPDATE dbo.Product SET stock = @s WHERE product_id = 1; SELECT 1 AS done", Ct, Int("@s", stock));
        }
    }

    [SqlFact]
    public async Task ReorderUsesAnEmptiedCartButNotAFullOne()
    {
        var (customer, cart) = await CustomerWithCart(2);
        Assert.Equal(0, await db.ExecuteAsync("dbo.Checkout_Cart", Ct, Int("@cart_id", cart), Flow.Id("@voucher_id", null),
            Text("@payment_method", "Cash", 20), Flow.Id("@card_id", null)));
        int order = await One("SELECT order_id FROM dbo.Orders WHERE cart_id=@c", Int("@c", cart));
        int address = await One("SELECT address_id FROM dbo.Address WHERE customer_id=@id", Int("@id", customer));
        Task<int> Reorder() => db.ExecuteAsync("dbo.Reorder", Ct, Int("@order_id", order), Int("@address_id", address));
        Assert.Equal(0, await Reorder());
        Assert.Equal(-2, await Reorder());
        int again = await One("SELECT dbo.h_MyActiveCart(@id)", Int("@id", customer));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Remove_From_Cart", Ct, Int("@cart_id", again), Int("@product_id", 1)));
        Assert.Equal(0, await Reorder());
        Assert.Equal(again, await One("SELECT dbo.h_MyActiveCart(@id)", Int("@id", customer)));
        Assert.Equal(2, await One("SELECT quantity FROM dbo.CartItem WHERE cart_id=@c", Int("@c", again)));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Cancel_Order", Ct, Int("@order_id", order)));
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
    public async Task CancellingOnePartRefundsOnlyItsShareOfTheVoucher()
    {
        var (customer, cart) = await CustomerWithCart();           // 1 × EGP 60 from Nile Kitchen
        await db.QueryAsync("UPDATE dbo.Product SET stock = stock + 10 WHERE product_id = 8; SELECT 1 AS done", Ct);
        Assert.Equal(0, await db.ExecuteAsync("dbo.Add_To_Cart", Ct, Int("@cart_id", cart), Int("@product_id", 8),
            Int("@quantity", 1), Text("@notes", null, 255)));                          // 1 × EGP 45 from Basil Pharmacy
        var code = "QA" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        Assert.Equal(0, await db.ExecuteAsync("dbo.Issue_Voucher", Ct, Int("@customer_id", customer), Text("@promo_code", code, 30),
            new SqlParameter("@is_percentage", true), Flow.Money("@amount", 50), Date("@expiry_date", Clock.Today.AddDays(7)), Int("@admin_id", 1)));
        int voucher = await One("SELECT voucher_id FROM dbo.Voucher WHERE promo_code=@p", Text("@p", code, 30));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Add_Card", Ct, Int("@customer_id", customer), Text("@card_no", "4111111111111111", 16, true),
            Text("@card_holder_name", "Qa Shopper", 100), Date("@expiration_date", Clock.Today.AddYears(1))));
        int card = await One("SELECT card_id FROM dbo.Card WHERE customer_id=@id", Int("@id", customer));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Checkout_Cart", Ct, Int("@cart_id", cart), Flow.Id("@voucher_id", voucher),
            Text("@payment_method", "Card", 20), Flow.Id("@card_id", card)));

        var order = (await db.QueryAsync("""
            SELECT o.order_id, o.discount_amount, p.amount, z.delivery_fee FROM dbo.Orders o JOIN dbo.Payment p ON p.order_id = o.order_id
            JOIN dbo.Zone z ON z.zone_id = o.zone_id WHERE o.cart_id = @c
            """, Ct, Int("@c", cart))).Single();
        decimal fee = Convert.ToDecimal(order["delivery_fee"]), paid = Convert.ToDecimal(order["amount"]);
        Assert.Equal(52.50m, Convert.ToDecimal(order["discount_amount"]));      // 50% of EGP 105
        Assert.Equal(105m + 2 * fee - 52.50m, paid);

        async Task<decimal> Cancel(int business) => Convert.ToDecimal((await db.QueryAsync("""
            DECLARE @part INT = (SELECT suborder_id FROM dbo.SubOrder WHERE order_id = @o AND business_id = @b);
            EXEC dbo.h_CancelSubOrder @part;
            SELECT refunded_amount FROM dbo.Payment WHERE order_id = @o;
            """, Ct, Int("@o", order.Number("order_id")), Int("@b", business))).Single()["refunded_amount"]);

        // Nile Kitchen's EGP 60 carried EGP 30 of the discount, so it returns 60 + fee − 30.
        Assert.Equal(30m + fee, await Cancel(1));
        Assert.Equal("Used", (await db.QueryAsync("SELECT status FROM dbo.Voucher WHERE voucher_id=@v", Ct, Int("@v", voucher))).Single().Text("status"));
        // Cancelling the rest returns every pound paid and gives the voucher back.
        Assert.Equal(paid, await Cancel(3));
        Assert.Equal("Unused", (await db.QueryAsync("SELECT status FROM dbo.Voucher WHERE voucher_id=@v", Ct, Int("@v", voucher))).Single().Text("status"));
        Assert.Equal(paid, Convert.ToDecimal((await db.QueryAsync("SELECT wallet_balance FROM dbo.Customer WHERE customer_id=@id", Ct,
            Int("@id", customer))).Single()["wallet_balance"]));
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
                   (SELECT cancel_reason FROM dbo.SubOrder WHERE suborder_id = @part) AS reason,
                   (SELECT refunded_amount FROM dbo.Payment WHERE order_id = @order) - @refunded AS refunded;
            ROLLBACK;
            """, Ct, Int("@cart", cart))).Single();
        Assert.Equal(("Cancelled", "No answer"), (result.Text("status"), result.Text("reason")));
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
