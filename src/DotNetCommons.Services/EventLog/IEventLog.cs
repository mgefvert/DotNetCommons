using System.Net;

namespace DotNetCommons.Services.EventLog;

/// <summary>
/// Records business events (not diagnostics or telemetry) to the shared <c>logs</c> tables. Events are buffered and
/// written in batches by a background writer, so <see cref="Log"/> returns immediately and never touches the database.
/// </summary>
public interface IEventLog
{
    /// <summary>
    /// Queue an event. Never blocks and never throws for runtime failures. If the buffer is full the event is
    /// dropped and counted, and the drop is reported later. Only programming errors (an empty
    /// <paramref name="action"/>) throw.
    /// </summary>
    /// <param name="level">Severity.</param>
    /// <param name="action">What happened: a route template, method or job name. Never a raw URL with IDs in it,
    /// since every distinct value becomes a row in <c>logs_actions</c>.</param>
    /// <param name="message">Human-readable summary, truncated to 255 characters.</param>
    /// <param name="user">The acting user's email, if any. Trimmed and lower-cased.</param>
    /// <param name="ip">The client address, if any. Stored as IPv6 (IPv4 is mapped), like <c>commondata</c>.</param>
    /// <param name="details">Extra data, serialized to JSON immediately so later changes to the object aren't recorded.</param>
    /// <param name="httpMethod">The HTTP verb when the action is an endpoint; part of the action's identity.</param>
    void Log(EventLevel level, string action, string message, string? user = null, IPAddress? ip = null,
        object? details = null, string? httpMethod = null);

    /// <summary>
    /// Queue an event and wait until it has been written. Use this for the few events that must survive a crash
    /// right after the call. It costs a database round trip per call.
    /// </summary>
    Task LogAsync(EventLevel level, string action, string message, string? user = null, IPAddress? ip = null,
        object? details = null, string? httpMethod = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Wait until every event queued before this call has been written (or permanently dropped as invalid).
    /// </summary>
    Task FlushAsync(CancellationToken cancellationToken = default);
}
