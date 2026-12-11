using System.Data;
using System.Data.Common;
using System.Text;

namespace DotNetCommons.Services.EventLog;

/// <summary>
/// <see cref="IEventLogStore"/> for the <c>logs*</c> tables in MySQL (see <c>Schema/tables</c>). Uses plain ADO.NET
/// through a connection factory, so it works with any MySQL ADO.NET provider (MySql.Data, MySqlConnector) without this
/// package depending on one. The SQL is MySQL dialect.
/// </summary>
public class MySqlEventLogStore(Func<DbConnection> connectionFactory) : IEventLogStore
{
    public Task<int> GetOrCreateSystemAsync(string appName, string environment, string hostName, CancellationToken cancellationToken)
    {
        return GetOrCreateAsync(
            "SELECT id FROM logs_systems WHERE appName = @p0 AND environment = @p1 AND hostName = @p2",
            "INSERT INTO logs_systems (appName, environment, hostName) VALUES (@p0, @p1, @p2)",
            [appName, environment, hostName], cancellationToken);
    }

    public Task<int> GetOrCreateActionAsync(string actionName, string httpMethod, CancellationToken cancellationToken)
    {
        return GetOrCreateAsync(
            "SELECT id FROM logs_actions WHERE actionName = @p0 AND httpMethod = @p1",
            "INSERT INTO logs_actions (actionName, httpMethod) VALUES (@p0, @p1)",
            [actionName, httpMethod], cancellationToken);
    }

    public Task<int> GetOrCreateUserAsync(string email, CancellationToken cancellationToken)
    {
        return GetOrCreateAsync(
            "SELECT id FROM logs_users WHERE email = @p0",
            "INSERT INTO logs_users (email) VALUES (@p0)",
            [email], cancellationToken);
    }

    public async Task InsertAsync(IReadOnlyList<EventLogRecord> records, CancellationToken cancellationToken)
    {
        if (records.Count == 0)
            return;

        await using var connection = await OpenAsync(cancellationToken);
        await using var command    = connection.CreateCommand();

        var sql = new StringBuilder("INSERT INTO logs (timeZ, level, ip, systemId, actionId, userId, message, details) VALUES ");
        for (var i = 0; i < records.Count; i++)
        {
            var r = records[i];
            if (i > 0)
                sql.Append(',');
            sql.Append($"(@t{i},@l{i},@i{i},@s{i},@a{i},@u{i},@m{i},@d{i})");

            AddParameter(command, $"@t{i}", r.TimeZ, DbType.DateTime);
            AddParameter(command, $"@l{i}", (byte)r.Level, DbType.Byte);
            AddParameter(command, $"@i{i}", r.Ip, DbType.Binary);
            AddParameter(command, $"@s{i}", r.SystemId, DbType.Int32);
            AddParameter(command, $"@a{i}", r.ActionId, DbType.Int32);
            AddParameter(command, $"@u{i}", r.UserId, DbType.Int32);
            AddParameter(command, $"@m{i}", r.Message, DbType.String);
            AddParameter(command, $"@d{i}", r.Details, DbType.String);
        }

        command.CommandText = sql.ToString();
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> PingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await OpenAsync(cancellationToken);
            await using var command    = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            await command.ExecuteScalarAsync(cancellationToken);
            return true;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>
    /// Look the row up first, so the common case doesn't consume an AUTO_INCREMENT value. On a miss, insert with
    /// <c>ON DUPLICATE KEY UPDATE id = LAST_INSERT_ID(id)</c>: if another process inserted the same key in the
    /// meantime, MySQL returns that row's ID instead of failing. <c>LAST_INSERT_ID()</c> is per connection, so it
    /// must be read on the same connection.
    /// </summary>
    private async Task<int> GetOrCreateAsync(string selectSql, string insertSql, object[] values, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        await using (var select = CreateCommand(connection, selectSql, values))
        {
            var existing = await select.ExecuteScalarAsync(cancellationToken);
            if (existing != null && existing != DBNull.Value)
                return Convert.ToInt32(existing);
        }

        await using (var insert = CreateCommand(connection, insertSql + " ON DUPLICATE KEY UPDATE id = LAST_INSERT_ID(id)", values))
            await insert.ExecuteNonQueryAsync(cancellationToken);

        await using var lastId = CreateCommand(connection, "SELECT LAST_INSERT_ID()", []);
        var id = Convert.ToInt32(await lastId.ExecuteScalarAsync(cancellationToken));
        if (id <= 0)
            throw new InvalidOperationException("MySQL returned no ID for the inserted row.");

        return id;
    }

    private async Task<DbConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = connectionFactory();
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

    private static DbCommand CreateCommand(DbConnection connection, string sql, object[] values)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        for (var i = 0; i < values.Length; i++)
            AddParameter(command, $"@p{i}", values[i], DbType.String);
        return command;
    }

    private static void AddParameter(DbCommand command, string name, object? value, DbType type)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.DbType        = type;
        parameter.Value         = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
