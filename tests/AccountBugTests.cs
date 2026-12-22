using System.Text.RegularExpressions;
using Marketplace;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static Marketplace.Database;

namespace Dawra.Tests;

// Regression tests for the account and admin bugs in docs/BUG_CHECK.md.
public class SqlAccountBugTests
{
    private const string Password = "DawraDemo123!";
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly Database db = new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["ConnectionStrings:Marketplace"] = SqlDatabase.Connection }).Build());
    private readonly AccountAccess access;

    public SqlAccountBugTests() => access = new AccountAccess(db, new PasswordHasher<string>(), NullLogger<AccountAccess>.Instance);

    private static string Unique() => Guid.NewGuid().ToString("N")[..10];

    private Task<int> CreateAdmin(string username, string hash) => db.ExecuteAsync("dbo.Create_Admin", Ct,
        Text("@first_name", "Qa", 30), Text("@middle_name", null, 30), Text("@last_name", "Admin", 30), Text("@username", username, 30),
        Text("@password_hash", hash, 256), Text("@email", username + "@example.test", 100), Text("@phone", "01000000088", 11, true),
        Date("@dob", new DateOnly(1990, 1, 1)), Text("@role", "Zone Admin", 20), Int("@zone_id", 1), Int("@super_admin_id", 1));

    [SqlFact]
    public async Task TheAdminLogNeverHoldsPasswordsOrContactDetails()
    {
        var username = "qa" + Unique();
        Assert.Equal(0, await CreateAdmin(username, access.Hash(username, Password)));
        var details = (await db.QueryAsync("SELECT TOP 1 details FROM dbo.AdminAudit WHERE action='Create_Admin' ORDER BY audit_id DESC", Ct)).Single().Text("details");
        Assert.Contains(username, details);
        foreach (var secret in new[] { "password", "AQAAAA", "@example.test", "01000000088", "1990" })
            Assert.DoesNotContain(secret, details);
    }

    private async Task<int> RegisterRider(string username, string plate, string license) => await db.ExecuteAsync("dbo.Rider_Register", Ct,
        Text("@first_name", "Qa", 30), Text("@middle_name", null, 30), Text("@last_name", "Rider", 30), Text("@username", username, 30),
        Text("@password_hash", access.Hash(username, Password), 256), Text("@email", username + "@example.test", 100), Text("@phone", null, 11, true),
        Date("@dob", null), Text("@vehicle_type", "Scooter", 30), Text("@plate_no", plate, 15), Text("@license_no", license, 20), Int("@zone_id", 4));

    [SqlFact]
    public async Task ArabicUsernamesEmailsPlatesAndCodesAreKeptAndStayDistinct()
    {
        var tag = Unique()[..6];
        string one = "يوسف" + tag, two = "سلمى" + tag;
        Assert.Equal(0, await RegisterRider(one, "س م " + tag, "رخصة " + tag));
        Assert.Equal(0, await RegisterRider(two, "ط ن " + tag, "تصريح " + tag));
        Assert.Equal(-2, await RegisterRider("x" + tag, "س م " + tag, "other " + tag));
        Assert.NotNull(await access.AuthenticateAsync(one, Password, "Rider", Ct));
        var row = (await db.QueryAsync("SELECT u.email, r.plate_no, r.license_no FROM dbo.Users u JOIN dbo.Rider r ON r.rider_id = u.user_id WHERE u.username = @n",
            Ct, Text("@n", one, 30))).Single();
        Assert.Equal((one + "@example.test", "س م " + tag, "رخصة " + tag), (row.Text("email"), row.Text("plate_no"), row.Text("license_no")));

        // A new rider starts offline and gets no orders until they go online.
        Assert.Equal(0, (await db.QueryAsync("SELECT COUNT(*) AS n FROM dbo.Rider r JOIN dbo.Users u ON u.user_id = r.rider_id WHERE u.username IN (@a, @b) AND r.is_available = 1",
            Ct, Text("@a", one, 30), Text("@b", two, 30))).Single().Number("n"));

        Task<int> Issue(string code) => db.ExecuteAsync("dbo.Issue_Voucher", Ct, Int("@customer_id", 17), Text("@promo_code", code, 30),
            Flag("@is_percentage", true), Flow.Money("@amount", 5), Date("@expiry_date", Clock.Today.AddDays(5)), Int("@admin_id", 1));
        Assert.Equal(0, await Issue("خصم" + tag));
        Assert.Equal(0, await Issue("هدية" + tag));
        Assert.Contains("خصم" + tag, (await db.QueryAsync("SELECT promo_code FROM dbo.h_MyVouchers(17)", Ct)).Select(v => v.Text("promo_code")));
    }

    [SqlFact]
    public async Task VoucherRefusalsSayWhy()
    {
        Task<int> Issue(int customer, int admin) => db.ExecuteAsync("dbo.Issue_Voucher", Ct, Int("@customer_id", customer), Text("@promo_code", "QA" + Unique(), 30),
            Flag("@is_percentage", true), Flow.Money("@amount", 5), Date("@expiry_date", Clock.Today.AddDays(5)), Int("@admin_id", admin));
        Assert.Equal(-3, await Issue(17, 3));   // a Maadi customer, the Zamalek admin
        Assert.Equal(-4, await Issue(21, 1));   // blacklisted in the demo data
        Assert.Contains("own zone", Messages.For("suspend", -3));
        Assert.DoesNotContain("blacklisted", Messages.For("issue", -3));
        Assert.Contains("blacklisted", Messages.For("issue", -4));
    }

    [SqlFact]
    public async Task TheMigrationCleansOldLogRowsAndKeepsTheRest()
    {
        var name = "qa" + Unique();
        async Task Log(string action, string details) => await db.QueryAsync(
            "INSERT INTO dbo.AdminAudit (admin_id, action, details) VALUES (1, @a, @d); SELECT 1 AS done", Ct, Text("@a", action, 100), Text("@d", details, 1000));
        await Log("Create_Admin", $"username={name}, password_hash=AQAAAAsecret==, email=a@example.test, phone=01000000000, dob=01/01/1990, role=Zone Admin, zone_id=2");
        await Log("Create_Zone", $"zone_name={name}, delivery_fee=5");
        await db.QueryAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "database", "migrations", "004-private-admin-log.sql")) + "\nSELECT 1 AS done", Ct);
        var rows = await db.QueryAsync("SELECT details FROM dbo.AdminAudit WHERE CHARINDEX(@n, details) > 0 ORDER BY audit_id", Ct, Text("@n", name, 30));
        Assert.Equal([$"username={name}, role=Zone Admin, zone_id=2", $"zone_name={name}, delivery_fee=5"], rows.Select(r => r.Text("details")));
    }
}
