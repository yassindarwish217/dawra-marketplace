using Marketplace;
using Microsoft.Extensions.Configuration;
using Xunit;
using static Marketplace.Database;
using static Marketplace.Flow;

namespace Dawra.Tests;

// A store gives back a new order it cannot take: the customer is refunded and can read why.
public class RejectTests
{
    private const int NileKitchen = 1, BasilPharmacy = 3;
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly Database db = new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["ConnectionStrings:Marketplace"] = SqlDatabase.Connection }).Build());

    private async Task<Row> One(string sql, params Microsoft.Data.SqlClient.SqlParameter[] p) => (await db.QueryAsync(sql, Ct, p)).Single();

    private async Task<int> NewProduct(int business, decimal price) => (await One("""
        INSERT INTO dbo.Product (name, price, discount_amount, category, is_available, stock, business_id)
        VALUES (CONCAT('Qa ', NEWID()), @price, 0, 'Drinks', 1, 10, @b); SELECT CAST(SCOPE_IDENTITY() AS INT) AS id
        """, Int("@b", business), Money("@price", price))).Number("id");

    private async Task<int> Partner(int business) =>
        (await One("SELECT partner_id FROM dbo.Business WHERE business_id = @b", Int("@b", business))).Number("partner_id");

    private async Task<int> Stock(int product) => (await One("SELECT stock FROM dbo.Product WHERE product_id = @p", Int("@p", product))).Number("stock");

    // A new customer in Maadi pays by card for two of each product. Returns the customer and the order.
    private async Task<(int Customer, int Order)> PaidOrder(params int[] products)
    {
        var name = "qa" + Guid.NewGuid().ToString("N")[..16];
        Assert.Equal(0, await db.ExecuteAsync("dbo.Customer_Register", Ct, Text("@first_name", "Qa", 30), Text("@middle_name", null, 30),
            Text("@last_name", "Shopper", 30), Text("@username", name, 30), Text("@password_hash", new string('x', 84), 256),
            Text("@email", name + "@example.test", 100), Text("@phone", null, 11), Date("@dob", null)));
        int customer = (await One("SELECT user_id FROM dbo.Users WHERE username = @n", Text("@n", name, 30))).Number("user_id");
        Assert.Equal(0, await db.ExecuteAsync("dbo.Add_Customer_Address", Ct, Int("@customer_id", customer), Text("@description", "1 Road 9", 150), Int("@zone_id", 1)));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Create_Cart", Ct, Int("@customer_id", customer)));
        int cart = (await One("SELECT cart_id FROM dbo.Cart WHERE customer_id = @c", Int("@c", customer))).Number("cart_id");
        foreach (var product in products)
            Assert.Equal(0, await db.ExecuteAsync("dbo.Add_To_Cart", Ct, Int("@cart_id", cart), Int("@product_id", product), Int("@quantity", 2), Text("@notes", null, 255)));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Add_Card", Ct, Int("@customer_id", customer), Text("@card_no", "4111111111111111", 16, true),
            Text("@card_holder_name", "Qa Shopper", 100), Date("@expiration_date", Clock.Today.AddYears(1))));
        int card = (await One("SELECT card_id FROM dbo.Card WHERE customer_id = @c", Int("@c", customer))).Number("card_id");
        Assert.Equal(0, await db.ExecuteAsync("dbo.Checkout_Cart", Ct, Int("@cart_id", cart), Id("@voucher_id", null), Text("@payment_method", "Card", 20), Id("@card_id", card)));
        return (customer, (await One("SELECT order_id FROM dbo.Orders WHERE cart_id = @c", Int("@c", cart))).Number("order_id"));
    }

    private Task<Row> Part(int order, int business) => One("""
        SELECT s.*, o.status AS order_status, pay.amount, pay.refunded_amount FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id = s.order_id
        JOIN dbo.Payment pay ON pay.order_id = o.order_id WHERE s.order_id = @o AND s.business_id = @b
        """, Int("@o", order), Int("@b", business));

    private async Task<int> Reject(int part, int business, string? reason, int? product = null) => await db.ExecuteAsync("dbo.Reject_SubOrder", Ct,
        Int("@suborder_id", part), Int("@partner_id", await Partner(business)), Text("@reason", reason, 20), Id("@product_id", product));

    private Task Hide(params int[] products) =>
        db.QueryAsync($"UPDATE dbo.Product SET is_available = 0 WHERE product_id IN ({string.Join(',', products)}); SELECT 1 AS done", Ct);

    [SqlFact]
    public async Task ASoldOutDishLeavesTheMenuAndTheOtherStoreKeepsItsPart()
    {
        int gone = await NewProduct(NileKitchen, 40), left = await NewProduct(NileKitchen, 30), pharmacy = await NewProduct(BasilPharmacy, 25);
        var (customer, order) = await PaidOrder(gone, left, pharmacy);
        var part = await Part(order, NileKitchen);
        Assert.Equal((8, 8), (await Stock(gone), await Stock(left)));

        Assert.Equal(0, await Reject(part.Number("suborder_id"), NileKitchen, "Sold out", gone));

        part = await Part(order, NileKitchen);
        Assert.Equal(("Cancelled", "Sold out", gone, "Placed"), (part.Text("status"), part.Text("cancel_reason"), part.Number("cancel_product_id"), part.Text("order_status")));
        // Only this store's products and delivery come back, and the customer has them in the wallet.
        Assert.Equal(140m + Convert.ToDecimal(part["delivery_fee"]), Convert.ToDecimal(part["refunded_amount"]));
        Assert.Equal(part["refunded_amount"], (await One("SELECT wallet_balance FROM dbo.Customer WHERE customer_id = @c", Int("@c", customer)))["wallet_balance"]);
        Assert.Equal("Placed", (await Part(order, BasilPharmacy)).Text("status"));
        Assert.Equal((0, 10, 8), (await Stock(gone), await Stock(left), await Stock(pharmacy)));
        await Hide(gone, left, pharmacy);
    }

    [SqlFact]
    public async Task OnlyTheStoreItselfCanRejectAndOnlyWhileTheOrderIsNew()
    {
        int product = await NewProduct(NileKitchen, 40), other = await NewProduct(NileKitchen, 30);
        var (_, order) = await PaidOrder(product);
        int part = (await Part(order, NileKitchen)).Number("suborder_id");

        Assert.Equal(-4, await Reject(part, BasilPharmacy, "Too busy"));
        Assert.Equal(-1, await Reject(part, NileKitchen, null));
        Assert.Equal(-1, await Reject(part, NileKitchen, "No answer"));
        Assert.Equal(-1, await Reject(part, NileKitchen, "Sold out", other));
        Assert.Equal("Placed", (await Part(order, NileKitchen)).Text("status"));

        Assert.Equal(0, await db.ExecuteAsync("dbo.Accept_SubOrder", Ct, Int("@suborder_id", part), Int("@partner_id", await Partner(NileKitchen))));
        Assert.Equal(-4, await Reject(part, NileKitchen, "Too busy"));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Cancel_Order", Ct, Int("@order_id", order)));
        await Hide(product, other);
    }

    [SqlFact]
    public async Task RejectingAndCancellingTogetherRefundsOnce()
    {
        int food = await NewProduct(NileKitchen, 40), pharmacy = await NewProduct(BasilPharmacy, 25);
        for (int round = 0; round < 5; round++)
        {
            var (customer, order) = await PaidOrder(food, pharmacy);
            int part = (await Part(order, NileKitchen)).Number("suborder_id");
            await Task.WhenAll(Reject(part, NileKitchen, "Closing"), db.ExecuteAsync("dbo.Cancel_Order", Ct, Int("@order_id", order)), Reject(part, NileKitchen, "Too busy"));

            var after = await Part(order, NileKitchen);
            Assert.Equal("Cancelled", after.Text("order_status"));
            Assert.Equal(after["amount"], after["refunded_amount"]);
            Assert.Equal(after["amount"], (await One("SELECT wallet_balance FROM dbo.Customer WHERE customer_id = @c", Int("@c", customer)))["wallet_balance"]);
            Assert.Equal((10, 10), (await Stock(food), await Stock(pharmacy)));
        }
        await Hide(food, pharmacy);
    }
}
