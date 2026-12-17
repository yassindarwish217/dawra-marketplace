using Marketplace;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static Marketplace.Database;

namespace Dawra.Tests;

public class ValidationTests
{
    [Theory]
    [InlineData("0", true)]
    [InlineData("99999999.99", true)]
    [InlineData("100000000", false)]
    [InlineData("4.009", false)]
    [InlineData("-3", false)]
    [InlineData("12,30", false)]
    [InlineData("1e3", false)]
    public void MoneyMatchesSqlPrecision(string input, bool valid) =>
        Assert.Equal(valid, Flow.Amount(input, out _));

    [Fact]
    public void EnforcesPasswordLimitsAndSaltsEachHash()
    {
        Assert.False(AccountAccess.ValidNewPassword(new string(' ', 12)));
        Assert.False(AccountAccess.ValidNewPassword(new string('a', 11)));
        Assert.True(AccountAccess.ValidNewPassword(new string('a', 128)));
        Assert.False(AccountAccess.ValidNewPassword(new string('a', 129)));
        var hasher = new PasswordHasher<string>();
        var access = new AccountAccess(new Database(new ConfigurationBuilder().Build()), hasher, NullLogger<AccountAccess>.Instance);
        const string password = "كلمة مرور طويلة 42";
        string hash = access.Hash("user", password);
        Assert.NotEqual(hash, access.Hash("user", password));
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword("user", hash, password));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword("user", hash, password.TrimEnd('2')));
        Assert.Throws<ArgumentException>(() => access.Hash("user", "short"));
    }
}

// SQL tests run only when DawraTestConnection names an isolated DawraQA_ database; otherwise they are skipped.
public sealed class SqlFactAttribute : FactAttribute
{
    public SqlFactAttribute() { if (!SqlDatabase.Available) Skip = SqlDatabase.Reason; }
}

public sealed class SqlTheoryAttribute : TheoryAttribute
{
    public SqlTheoryAttribute() { if (!SqlDatabase.Available) Skip = SqlDatabase.Reason; }
}

public static class SqlDatabase
{
    public const string Reason = "Set DawraTestConnection to an isolated, seeded DawraQA_ database to run SQL tests.";
    public static string? Connection => Environment.GetEnvironmentVariable("DawraTestConnection");
    public static bool Available => Connection is { } c &&
        new SqlConnectionStringBuilder(c).InitialCatalog.StartsWith("DawraQA_", StringComparison.Ordinal);
}

public class SqlWorkflowTests
{
    private const string Password = "DawraDemo123!";
    private readonly Database db;
    private readonly AccountAccess access;
    private static readonly CancellationToken Ct = CancellationToken.None;

    public SqlWorkflowTests()
    {
        if (!SqlDatabase.Available) throw new InvalidOperationException(SqlDatabase.Reason);
        var connection = SqlDatabase.Connection;
        db = new Database(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string,string?> { ["ConnectionStrings:Marketplace"] = connection }).Build());
        access = new AccountAccess(db, new PasswordHasher<string>(), NullLogger<AccountAccess>.Instance);
    }

    [SqlTheory]
    [InlineData("Test-Acceptance.sql")]
    [InlineData("Test-Inventory.sql")]
    public async Task SqlRegressions(string file) =>
        await db.QueryAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, file)), Ct);

    [SqlTheory]
    [InlineData("Customer")]
    [InlineData("Partner")]
    [InlineData("Rider")]
    [InlineData("Admin")]
    public async Task SeedRequiresCorrectPasswordAndRole(string role)
    {
        var name = role.ToLowerInvariant() + "_demo";
        var principal = await access.AuthenticateAsync(name, Password, role, Ct);
        Assert.NotNull(principal);
        Assert.True(principal.IsInRole(role));
        Assert.True(await access.IsCurrentAsync(principal, Ct));
        Assert.Null(await access.AuthenticateAsync(name, Password + "x", role, Ct));
        Assert.Null(await access.AuthenticateAsync(name, Password, role == "Admin" ? "Customer" : "Admin", Ct));
    }

    [SqlFact]
    public async Task LiftingBlacklistDoesNotReviveOldSession()
    {
        var principal = await access.AuthenticateAsync("user23_demo", Password, "Customer", Ct);
        Assert.NotNull(principal);
        Assert.Equal(0, await db.ExecuteAsync("dbo.Blacklist_Customer", Ct,
            Int("@customer_id",23), Int("@admin_id",1), Text("@reason","Session check",255)));
        try
        {
            Assert.False(await access.IsCurrentAsync(principal, Ct));
            Assert.Null(await access.AuthenticateAsync("user23_demo", Password, "Customer", Ct));
        }
        finally
        {
            Assert.Equal(0, await db.ExecuteAsync("dbo.Lift_Customer_Blacklist", Ct, Int("@customer_id",23), Int("@admin_id",1)));
        }
        Assert.False(await access.IsCurrentAsync(principal, Ct));
    }

    [SqlFact]
    public async Task StaleQuoteFailsAndConcurrentRetriesOnlyDeductOnce()
    {
        var name = "qa" + Guid.NewGuid().ToString("N")[..16];
        Task<int> Register() => db.ExecuteAsync("dbo.Customer_Register", Ct,
            Text("@first_name","Mona",30), Text("@middle_name",null,30), Text("@last_name","Ali",30),
            Text("@username",name,30), Text("@password_hash",access.Hash(name,Password),256),
            Text("@email",name+"@example.test",100), Text("@phone",null,11), Date("@dob",null));
        Assert.Equal(0, await Register());
        Assert.Equal(-2, await Register());
        var customer = (await db.QueryAsync("SELECT user_id FROM dbo.Users WHERE username=@name", Ct, Text("@name",name,30))).Single().Number("user_id");
        Assert.Equal(0, await db.ExecuteAsync("dbo.Add_Customer_Address", Ct, Int("@customer_id",customer), Text("@description","12 Road 9",150), Int("@zone_id",1)));
        Assert.Equal(0, await db.ExecuteAsync("dbo.Create_Cart", Ct, Int("@customer_id",customer)));
        var cart = (await db.QueryAsync("SELECT cart_id FROM dbo.Cart WHERE customer_id=@id", Ct, Int("@id",customer))).Single().Number("cart_id");
        Assert.Equal(0, await db.ExecuteAsync("dbo.Add_To_Cart", Ct, Int("@cart_id",cart), Int("@product_id",1), Int("@quantity",1), Text("@notes","Mild",255)));
        async Task<int> Stock() => (await db.QueryAsync("SELECT stock FROM dbo.Product WHERE product_id=1", Ct)).Single().Number("stock");
        int before = await Stock();
        Task<int> Checkout(string note) => db.ExecuteAsync("dbo.Checkout_Cart", Ct, Int("@cart_id",cart),
            Flow.Id("@voucher_id",null), Text("@payment_method","Cash",20), Flow.Id("@card_id",null),
            Flow.Money("@expected_total",80), Int("@expected_customer",customer), Int("@expected_zone",1),
            Text("@expected_address","12 Road 9",150), new SqlParameter("@expected_items",
                System.Text.Json.JsonSerializer.Serialize(new[]{new { Product=1, Business=1, Quantity=1, Price=60, Notes=note }})));
        Assert.Equal(-10, await Checkout("Spicy"));
        Assert.Equal(before, await Stock());
        var codes = await Task.WhenAll(Checkout("Mild"), Checkout("Mild"));
        Assert.Equal(new[]{-4,0}, codes.Order().ToArray());
        var order = Assert.Single(await db.QueryAsync("SELECT order_id FROM dbo.Orders WHERE cart_id=@id", Ct, Int("@id",cart)));
        Assert.Equal(before-1, await Stock());
        Assert.Equal(0, await db.ExecuteAsync("dbo.Cancel_Order", Ct, Int("@order_id",order.Number("order_id"))));
        Assert.Equal(before, await Stock());
    }
}
