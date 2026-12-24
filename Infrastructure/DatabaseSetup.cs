using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace Marketplace;

// Creates the Dawra database when it is missing, installs the baseline schema (and the demo data when asked),
// then applies every script in database/migrations that has not run yet, and those in database/demo when demo data is
// turned on. Each script runs in one transaction and is recorded in dbo.SchemaVersions, so an existing database is
// upgraded in place.
public sealed partial class DatabaseSetup(IConfiguration settings, IHostEnvironment environment, ILogger<DatabaseSetup> logger)
{
    private string Folder => Path.Combine(environment.ContentRootPath, "database");

    public async Task RunAsync(CancellationToken ct)
    {
        var connection = settings.GetConnectionString("Marketplace");
        if (string.IsNullOrWhiteSpace(connection)) return;
        await RunAsync(connection, settings.GetValue("Database:SeedDemoData", false), ct);
    }

    public async Task RunAsync(string connectionString, bool seedDemo, CancellationToken ct)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var name = builder.InitialCatalog;
        if (!SafeName().IsMatch(name)) throw new InvalidOperationException("The database name must use letters, digits and underscores.");

        await WaitForServerAsync(new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" }.ConnectionString, ct);
        await using (var master = new SqlConnection(new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" }.ConnectionString))
        {
            await master.OpenAsync(ct);
            await using var create = new SqlCommand($"IF DB_ID(@name) IS NULL CREATE DATABASE [{name}];", master);
            create.Parameters.AddWithValue("@name", name);
            await create.ExecuteNonQueryAsync(ct);
        }

        await using var db = new SqlConnection(connectionString);
        await db.OpenAsync(ct);
        await ExecuteAsync(db, null, """
            IF OBJECT_ID('dbo.SchemaVersions') IS NULL
                CREATE TABLE dbo.SchemaVersions (script VARCHAR(200) PRIMARY KEY, applied_at DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
            """, ct);

        if (!await HasTableAsync(db, "Users", ct))
        {
            logger.LogInformation("Installing the Dawra baseline schema in {Database}", name);
            await using var transaction = (SqlTransaction)await db.BeginTransactionAsync(ct);
            await ExecuteBatchesAsync(db, transaction, StripDatabaseLines(await ReadAsync("schema.sql", ct)), ct);
            if (seedDemo) await ExecuteBatchesAsync(db, transaction, StripDatabaseLines(await ReadAsync("demo-data.sql", ct)), ct);
            await ExecuteBatchesAsync(db, transaction, await ReadAsync("product-categories.sql", ct), ct);
            await ExecuteAsync(db, transaction, "INSERT INTO dbo.SchemaVersions (script) VALUES ('000-baseline')", ct);
            await transaction.CommitAsync(ct);
        }
        else if (!await IsAppliedAsync(db, "000-baseline", ct))
            await ExecuteAsync(db, null, "INSERT INTO dbo.SchemaVersions (script) VALUES ('000-baseline')", ct);

        await RunFolderAsync(db, "migrations", "", ct);

        // Procedures, functions, views and triggers are re-applied whenever objects.sql changes.
        var objects = await ReadAsync("objects.sql", ct);
        var version = "objects-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(objects)))[..16];
        if (!await IsAppliedAsync(db, version, ct))
        {
            logger.LogInformation("Applying database objects {Version}", version);
            await using var transaction = (SqlTransaction)await db.BeginTransactionAsync(ct);
            await ExecuteBatchesAsync(db, transaction, objects, ct);
            await using var record = new SqlCommand("DELETE FROM dbo.SchemaVersions WHERE script LIKE 'objects-%'; INSERT INTO dbo.SchemaVersions (script) VALUES (@script)", db, transaction);
            record.Parameters.AddWithValue("@script", version);
            await record.ExecuteNonQueryAsync(ct);
            await transaction.CommitAsync(ct);
        }

        // More demo stores and dishes, added once to new and existing demo databases.
        if (seedDemo) await RunFolderAsync(db, "demo", "demo-", ct);
    }

    // Runs the numbered scripts of a folder that this database has not had yet.
    private async Task RunFolderAsync(SqlConnection db, string folder, string prefix, CancellationToken ct)
    {
        var path = Path.Combine(Folder, folder);
        foreach (var file in Directory.Exists(path) ? Directory.GetFiles(path, "*.sql").Order(StringComparer.Ordinal).ToArray() : [])
        {
            var script = prefix + Path.GetFileNameWithoutExtension(file);
            if (await IsAppliedAsync(db, script, ct)) continue;
            logger.LogInformation("Applying database script {Script}", script);
            await using var transaction = (SqlTransaction)await db.BeginTransactionAsync(ct);
            await ExecuteBatchesAsync(db, transaction, await File.ReadAllTextAsync(file, ct), ct);
            await using var record = new SqlCommand("INSERT INTO dbo.SchemaVersions (script) VALUES (@script)", db, transaction);
            record.Parameters.AddWithValue("@script", script);
            await record.ExecuteNonQueryAsync(ct);
            await transaction.CommitAsync(ct);
        }
    }

    private async Task WaitForServerAsync(string master, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await using var connection = new SqlConnection(master);
                await connection.OpenAsync(ct);
                return;
            }
            catch (SqlException) when (attempt < 30)
            {
                logger.LogInformation("Waiting for SQL Server ({Attempt}/30)", attempt);
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }
    }

    private Task<string> ReadAsync(string file, CancellationToken ct) => File.ReadAllTextAsync(Path.Combine(Folder, file), ct);

    internal static string StripDatabaseLines(string sql) => UseOrCreate().Replace(sql, "");

    internal static IEnumerable<string> Batches(string sql) =>
        GoLine().Split(sql).Where(batch => !string.IsNullOrWhiteSpace(batch));

    private static async Task ExecuteBatchesAsync(SqlConnection db, SqlTransaction? transaction, string sql, CancellationToken ct)
    {
        foreach (var batch in Batches(sql)) await ExecuteAsync(db, transaction, batch, ct);
    }

    private static async Task ExecuteAsync(SqlConnection db, SqlTransaction? transaction, string sql, CancellationToken ct)
    {
        await using var command = new SqlCommand(sql, db, transaction) { CommandTimeout = 120 };
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<bool> HasTableAsync(SqlConnection db, string table, CancellationToken ct)
    {
        await using var command = new SqlCommand("SELECT OBJECT_ID(@name, 'U')", db);
        command.Parameters.AddWithValue("@name", "dbo." + table);
        return await command.ExecuteScalarAsync(ct) is not (null or DBNull);
    }

    private static async Task<bool> IsAppliedAsync(SqlConnection db, string script, CancellationToken ct)
    {
        await using var command = new SqlCommand("SELECT COUNT(*) FROM dbo.SchemaVersions WHERE script = @script", db);
        command.Parameters.AddWithValue("@script", script);
        return (int)(await command.ExecuteScalarAsync(ct))! > 0;
    }

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_]{0,79}$")]
    private static partial Regex SafeName();
    [GeneratedRegex(@"(?im)^[ \t]*GO[ \t]*\r?$")]
    private static partial Regex GoLine();
    [GeneratedRegex(@"(?im)^[ \t]*(CREATE[ \t]+DATABASE|USE)[ \t]+[A-Za-z0-9_]+[ \t]*;?[ \t]*\r?$")]
    private static partial Regex UseOrCreate();
}
