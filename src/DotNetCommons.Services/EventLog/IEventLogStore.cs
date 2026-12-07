namespace DotNetCommons.Services.EventLog;

/// <summary>
/// A row ready for <c>logs</c>, with dimensions already resolved to IDs.
/// </summary>
public readonly record struct EventLogRecord(
    DateTime TimeZ, EventLevel Level, byte[]? Ip, int SystemId, int ActionId, int? UserId, string Message, string? Details);

/// <summary>
/// Persistence for <see cref="EventLogWriter"/>. Only the writer's single background loop calls it, so
/// implementations don't need to be thread-safe within one process. They must be safe across processes: the
/// <c>GetOrCreate</c> methods may race with other processes and must still return the one existing ID.
/// </summary>
public interface IEventLogStore
{
    Task<int> GetOrCreateSystemAsync(string appName, string environment, string hostName, CancellationToken cancellationToken);
    Task<int> GetOrCreateActionAsync(string actionName, string httpMethod, CancellationToken cancellationToken);
    Task<int> GetOrCreateUserAsync(string email, CancellationToken cancellationToken);

    /// <summary>Insert all records atomically (one statement or one transaction).</summary>
    Task InsertAsync(IReadOnlyList<EventLogRecord> records, CancellationToken cancellationToken);

    /// <summary>True if the database is reachable. Used to tell an outage (retry) from a bad row (isolate and drop).</summary>
    Task<bool> PingAsync(CancellationToken cancellationToken);
}
