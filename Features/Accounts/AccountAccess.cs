using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace Marketplace;

public sealed class AccountAccess(Database database, IPasswordHasher<string> passwords, ILogger<AccountAccess> logger)
{
    public const int PasswordLimit = 128;

    public static bool ValidNewPassword(string value) =>
        value.Length is >= 12 and <= PasswordLimit && !string.IsNullOrWhiteSpace(value);

    public string Hash(string username, string password)
    {
        if (!ValidNewPassword(password)) throw new ArgumentException("Invalid password length.");
        return passwords.HashPassword(username, password);
    }

    public async Task<ClaimsPrincipal?> AuthenticateAsync(string username, string password, string role, CancellationToken ct)
    {
        if (username.Length is < 1 or > 30 || password.Length is < 1 or > PasswordLimit ||
            !Html.Roles.Contains(role)) return null;
        var row = (await database.QueryAsync("""
            SELECT u.user_id, u.password_hash, u.session_key
            FROM dbo.Users u JOIN dbo.ActiveRoles r ON r.user_id = u.user_id
            WHERE u.username = @name AND r.role_name = @role
            """, ct, Database.Text("@name", username, 30), Database.Text("@role", role, 20))).SingleOrDefault();
        if (row is null)
        {
            // Use the same expensive operation when no matching role exists.
            passwords.HashPassword(username, password);
            return null;
        }
        if (passwords.VerifyHashedPassword(username, row.Text("password_hash"), password) == PasswordVerificationResult.Failed)
            return null;

        logger.LogInformation("Signed in account {UserId} as {Role}", row.Number("user_id"), role);
        return new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, row.Text("user_id")),
            new Claim(ClaimTypes.Name, username),
            new Claim(ClaimTypes.Role, role),
            new Claim("session_key", row.Text("session_key"))
        ], CookieAuthenticationDefaults.AuthenticationScheme));
    }

    public async Task<bool> IsCurrentAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !Guid.TryParse(principal.FindFirstValue("session_key"), out var key)) return false;

        var roles = await database.QueryAsync("""
            SELECT 1 FROM dbo.ActiveRoles
            WHERE user_id=@id AND role_name=@role AND session_key=@key
            """, ct, Database.Int("@id", id), Database.Text("@role", principal.FindFirstValue(ClaimTypes.Role), 20),
            new Microsoft.Data.SqlClient.SqlParameter("@key", key));
        return roles.Count == 1;
    }
}

public sealed class SessionEvents(AccountAccess access) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        if (context.Principal is not null && await access.IsCurrentAsync(context.Principal, context.HttpContext.RequestAborted))
            return;
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(context.Scheme.Name);
    }
}
