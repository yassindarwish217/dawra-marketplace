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

    public async Task<List<Row>> QueryAsync(string query, CancellationToken ct, params SqlParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand(query, connection);
        command.Parameters.AddRange(parameters);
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

    // SQL Server error 1205: this transaction was chosen as a deadlock victim and rolled back. It is safe to run again.
    private const int Deadlock = 1205;
    private const int Attempts = 3;

    public async Task<int> ExecuteAsync(string procedure, CancellationToken ct, params SqlParameter[] parameters)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await ExecuteOnceAsync(procedure, ct, parameters);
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
