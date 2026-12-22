using System.Data;
using Microsoft.Data.SqlClient;

namespace Marketplace;

public sealed class Database(IConfiguration settings)
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(settings.GetConnectionString("Marketplace"));

    private async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(settings.GetConnectionString("Marketplace"));
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    // Reads can also lose a deadlock against a checkout or a dispatch round, so they are retried the same way.
    public Task<List<Row>> QueryAsync(string query, CancellationToken ct, params SqlParameter[] parameters) =>
        RetryAsync(() => QueryOnceAsync(query, ct, parameters), ct);

    private async Task<List<Row>> QueryOnceAsync(string query, CancellationToken ct, SqlParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand(query, connection);
        command.Parameters.AddRange(parameters);
        try
        {
            await using var reader = await command.ExecuteReaderAsync(ct);
            var rows = new List<Row>();
            while (await reader.ReadAsync(ct))
            {
                var row = new Row();
                for (int i = 0; i < reader.FieldCount; i++)
                    row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                rows.Add(row);
            }
            return rows;
        }
        finally
        {
            command.Parameters.Clear();
        }
    }

    // SQL Server error 1205: this transaction was chosen as a deadlock victim and rolled back. It is safe to run again.
    private const int Deadlock = 1205;
    private const int Attempts = 3;

    public Task<int> ExecuteAsync(string procedure, CancellationToken ct, params SqlParameter[] parameters) =>
        RetryAsync(() => ExecuteOnceAsync(procedure, ct, parameters), ct);

    private static async Task<T> RetryAsync<T>(Func<Task<T>> work, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await work();
            }
            catch (SqlException error) when (error.Number == Deadlock && attempt < Attempts)
            {
                await Task.Delay(Random.Shared.Next(40, 120) * attempt, ct);
            }
        }
    }

    private async Task<int> ExecuteOnceAsync(string procedure, CancellationToken ct, SqlParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        // Procedures use zero for success. Disposal also rolls back on cancellation or failure.
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await using var command = new SqlCommand(procedure, connection, transaction) { CommandType = CommandType.StoredProcedure };
        command.Parameters.AddRange(parameters);
        var result = command.Parameters.Add("@return_value", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;
        try
        {
            await command.ExecuteNonQueryAsync(ct);
            int code = (int)result.Value;
            // The acting admin is @super_admin_id when present (then @admin_id is the admin being changed).
            if (code == 0 && (parameters.FirstOrDefault(p => p.ParameterName == "@super_admin_id")
                    ?? parameters.FirstOrDefault(p => p.ParameterName == "@admin_id")) is { Value: int admin })
                await AuditAsync(connection, transaction, admin, procedure, parameters, ct);
            if (code == 0) await transaction.CommitAsync(ct);
            else await transaction.RollbackAsync(ct);
            return code;
        }
        finally
        {
            // Free the parameters so a retry can attach them to a new command.
            command.Parameters.Clear();
        }
    }

    // Personal and secret values stay out of the log, which every admin can read.
    private static readonly HashSet<string> Unlogged = ["@super_admin_id", "@return_value", "@password_hash", "@email", "@phone", "@dob"];

    // Every successful admin action is written to dbo.AdminAudit in the same transaction.
    private static async Task AuditAsync(SqlConnection connection, SqlTransaction transaction, int admin, string procedure,
        SqlParameter[] parameters, CancellationToken ct)
    {
        var details = string.Join(", ", parameters.Where(p => !Unlogged.Contains(p.ParameterName))
            .Select(p => $"{p.ParameterName.TrimStart('@')}={(p.Value is DBNull ? "" : Convert.ToString(p.Value, System.Globalization.CultureInfo.InvariantCulture))}"));
        await using var audit = new SqlCommand("INSERT INTO dbo.AdminAudit (admin_id, action, details) VALUES (@a, @p, @d)", connection, transaction);
        audit.Parameters.Add(new SqlParameter("@a", SqlDbType.Int) { Value = admin });
        audit.Parameters.Add(new SqlParameter("@p", SqlDbType.NVarChar, 100) { Value = procedure.Replace("dbo.", "") });
        audit.Parameters.Add(new SqlParameter("@d", SqlDbType.NVarChar, 1000) { Value = details.Length > 1000 ? details[..1000] : details });
        await audit.ExecuteNonQueryAsync(ct);
    }

    public static SqlParameter Text(string name, string? value, int size, bool fixedLength = false) =>
        new(name, fixedLength ? SqlDbType.Char : SqlDbType.NVarChar, size) { Value = string.IsNullOrEmpty(value) ? DBNull.Value : value };
    public static SqlParameter Int(string name, int value) => new(name, SqlDbType.Int) { Value = value };
    public static SqlParameter Date(string name, DateOnly? value) => new(name, SqlDbType.Date) { Value = (object?)value ?? DBNull.Value };
    public static SqlParameter Flag(string name, bool value) => new(name, SqlDbType.Bit) { Value = value };
}

public sealed class Row : Dictionary<string, object?>
{
    public string Text(string key) => Convert.ToString(this.GetValueOrDefault(key), System.Globalization.CultureInfo.InvariantCulture) ?? "";
    public int Number(string key) => Convert.ToInt32(this.GetValueOrDefault(key));
    public bool Flag(string key) => Convert.ToBoolean(this.GetValueOrDefault(key));
}
