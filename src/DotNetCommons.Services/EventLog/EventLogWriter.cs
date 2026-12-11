using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace DotNetCommons.Services.EventLog;

/// <summary>
/// The buffered <see cref="IEventLog"/>. Callers put events on a bounded channel; one background loop per process
/// collects them for <see cref="EventLogOptions.FlushInterval"/> after the first arrives, resolves the dimension IDs
/// (cached, so in-process races can't happen) and writes each batch with one INSERT.
/// <para>
/// Register it as a singleton through a factory or type registration so the container disposes it. Disposal drains
/// the buffer, so an ASP.NET host or an <c>await using</c> service provider flushes on shutdown. A hard kill or power
/// loss still loses whatever is buffered (up to about one flush interval, more during a database outage).
/// </para>
/// </summary>
public sealed class EventLogWriter : IEventLog, IAsyncDisposable, IDisposable
{
    internal const int MaxMessageLength = 255;
    internal const int MaxActionLength = 255;
    internal const int MaxHttpMethodLength = 20;
    internal const int MaxEmailLength = 255;
    internal const string DroppedAction = "EventLog.Dropped";

    private readonly IEventLogStore _store;
    private readonly EventLogOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly Channel<QueueItem> _channel;
    private readonly CancellationTokenSource _abort = new();
    private readonly Task _loop;

    // Touched only by the background loop.
    private readonly Dictionary<(string Name, string Method), int> _actions = new(ActionKeyComparer.Instance);
    private readonly Dictionary<string, int> _users = new(StringComparer.OrdinalIgnoreCase);
    private int? _systemId;
    private EventLogEntry? _dropReport;

    private long _dropped;
    private int _disposed;

    public EventLogWriter(IEventLogStore store, EventLogOptions options, ILogger<EventLogWriter> logger, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(options.AppName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.Capacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxBatchSize);

        _store   = store;
        _options = options;
        _time    = time;
        _logger  = logger;
        _channel = Channel.CreateBounded<QueueItem>(new BoundedChannelOptions(options.Capacity)
        {
            // Wait (not DropWrite) so that TryWrite reports a full buffer. DropWrite returns true and silently discards.
            FullMode     = BoundedChannelFullMode.Wait,
            SingleReader = true
        });

        if (options.FlushOnProcessExit)
        {
            AppDomain.CurrentDomain.ProcessExit        += OnProcessExit;
            AppDomain.CurrentDomain.UnhandledException += OnProcessExit;
        }

        _loop = Task.Run(RunAsync);
    }

    /// <summary>Events dropped because the buffer was full, the writer was disposed, or the row was rejected,
    /// and not yet reported.</summary>
    public long PendingDropCount => Interlocked.Read(ref _dropped);

    public void Log(EventLevel level, string action, string message, string? user = null, IPAddress? ip = null,
        object? details = null, string? httpMethod = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);

        var entry = CreateEntry(level, action, message, user, ip, details, httpMethod);
        if (entry == null)
            return;

        if (!_channel.Writer.TryWrite(new QueueItem(entry, null)))
            Interlocked.Increment(ref _dropped);
    }

    private EventLogEntry? CreateEntry(EventLevel level, string action, string message, string? user, IPAddress? ip,
        object? details, string? httpMethod)
    {
        try
        {
            return new EventLogEntry(
                Truncate(_time.GetUtcNow().UtcDateTime, TimeSpan.TicksPerSecond),
                level,
                Truncate(action.Trim(), MaxActionLength),
                Truncate(httpMethod?.Trim().ToUpperInvariant() ?? "", MaxHttpMethodLength),
                NormalizeEmail(user),
                ip == null ? null : ip.MapToIPv6().GetAddressBytes(),
                Truncate(message ?? "", MaxMessageLength),
                SerializeDetails(details));
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to capture event {Action}; dropped", action);
            Interlocked.Increment(ref _dropped);
            return null;
        }
    }

    public async Task LogAsync(EventLevel level, string action, string message, string? user = null, IPAddress? ip = null,
        object? details = null, string? httpMethod = null, CancellationToken cancellationToken = default)
    {
        Log(level, action, message, user, ip, details, httpMethod);
        await FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        var flush = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            // WriteAsync rather than TryWrite: a flush request must not be dropped when the buffer is full.
            await _channel.Writer.WriteAsync(new QueueItem(null, flush), cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelClosedException)
        {
            // Disposing or disposed: the final drain covers everything queued before this call.
            await _loop.WaitAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        await flush.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            await _loop.ConfigureAwait(false);
            return;
        }

        if (_options.FlushOnProcessExit)
        {
            AppDomain.CurrentDomain.ProcessExit        -= OnProcessExit;
            AppDomain.CurrentDomain.UnhandledException -= OnProcessExit;
        }

        _channel.Writer.TryComplete();

        var finished = await Task.WhenAny(_loop, Task.Delay(_options.ShutdownTimeout, _time)).ConfigureAwait(false);
        if (finished != _loop)
        {
            _logger.LogError("Event log did not drain within {Timeout}; abandoning buffered events", _options.ShutdownTimeout);
            await _abort.CancelAsync().ConfigureAwait(false);
        }

        await _loop.ConfigureAwait(false);
        _abort.Dispose();

        var lost = Interlocked.Exchange(ref _dropped, 0);
        if (lost > 0)
            _logger.LogError("Event log shut down with {Count} events dropped or lost", lost);
    }

    public void Dispose()
    {
        // No SynchronizationContext is involved (the loop uses ConfigureAwait(false)), so blocking here is safe.
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private void OnProcessExit(object? sender, EventArgs e)
    {
        try
        {
            Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Event log flush on process exit failed");
        }
    }

    // ---- Background loop ----

    private async Task RunAsync()
    {
        var reader  = _channel.Reader;
        var batch   = new List<EventLogEntry>(_options.MaxBatchSize);
        var flushes = new List<TaskCompletionSource>();

        try
        {
            // A pending drop report starts a batch by itself; otherwise wait for the first event.
            while (_dropReport != null || await reader.WaitToReadAsync(_abort.Token).ConfigureAwait(false))
            {
                await CollectBatchAsync(reader, batch, flushes).ConfigureAwait(false);

                // After the collected events, which were queued before the drops were noticed.
                if (_dropReport != null)
                {
                    batch.Add(_dropReport);
                    _dropReport = null;
                }

                if (batch.Count > 0)
                    await WriteWithRetryAsync(batch).ConfigureAwait(false);

                batch.Clear();
                ReportDrops();

                foreach (var flush in flushes)
                    flush.TrySetResult();
                flushes.Clear();
            }
        }
        catch (Exception) when (_abort.IsCancellationRequested)
        {
            // Shutdown timed out mid-write; the finally block counts what was lost.
        }
        catch (Exception e)
        {
            // Should not happen; WriteWithRetryAsync handles store failures. Don't take the process down.
            _logger.LogCritical(e, "Event log writer stopped unexpectedly");
        }
        finally
        {
            Interlocked.Add(ref _dropped, batch.Count);
            foreach (var flush in flushes)
                flush.TrySetCanceled();

            // Anything left after an abort or crash is lost; cancel waiting flushes so callers don't hang.
            _channel.Writer.TryComplete();
            while (reader.TryRead(out var item))
            {
                if (item.Flush != null)
                    item.Flush.TrySetCanceled();
                else
                    Interlocked.Increment(ref _dropped);
            }
        }
    }

    /// <summary>
    /// Collect until the flush interval has passed since the first event, the batch is full, a flush is requested,
    /// or the channel is completed (shutdown drains immediately without waiting out the interval).
    /// </summary>
    private async Task CollectBatchAsync(ChannelReader<QueueItem> reader, List<EventLogEntry> batch, List<TaskCompletionSource> flushes)
    {
        using var window = new CancellationTokenSource(_options.FlushInterval, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(window.Token, _abort.Token);
        var bytes = 0L;

        while (true)
        {
            while (reader.TryRead(out var item))
            {
                if (item.Flush != null)
                {
                    // Write what we have now; items behind the marker go in the next batch, preserving order.
                    flushes.Add(item.Flush);
                    return;
                }

                var entry = item.Entry!;
                batch.Add(entry);
                bytes += entry.ApproximateSize;
                if (batch.Count >= _options.MaxBatchSize || bytes >= _options.MaxBatchBytes)
                    return;
            }

            try
            {
                if (!await reader.WaitToReadAsync(linked.Token).ConfigureAwait(false))
                    return; // Completed and empty.
            }
            catch (OperationCanceledException) when (window.IsCancellationRequested && !_abort.IsCancellationRequested)
            {
                return; // Interval elapsed.
            }
        }
    }

    private async Task WriteWithRetryAsync(List<EventLogEntry> batch)
    {
        var delay = TimeSpan.FromTicks(Math.Min(TimeSpan.TicksPerSecond, _options.MaxRetryDelay.Ticks));

        while (true)
        {
            try
            {
                await WriteAsync(batch).ConfigureAwait(false);
                return;
            }
            catch (Exception e) when (!_abort.IsCancellationRequested)
            {
                if (await _store.PingAsync(_abort.Token).ConfigureAwait(false))
                {
                    // The database is up, so something in this batch is bad. Bisect to find and drop it.
                    await IsolateBadRowsAsync(batch, e).ConfigureAwait(false);
                    return;
                }

                _logger.LogWarning(e, "Event log database unavailable; retrying {Count} events in {Delay}", batch.Count, delay);
                await Task.Delay(delay, _time, _abort.Token).ConfigureAwait(false);
                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, _options.MaxRetryDelay.Ticks));
            }
        }
    }

    private async Task IsolateBadRowsAsync(List<EventLogEntry> batch, Exception error)
    {
        if (batch.Count == 1)
        {
            var entry = batch[0];
            _logger.LogError(error, "Event log rejected event {Action} at {Time} ({Message}); dropped",
                entry.Action, entry.TimeZ, entry.Message);
            Interlocked.Increment(ref _dropped);
            return;
        }

        var half = batch.Count / 2;
        await WriteWithRetryAsync(batch.GetRange(0, half)).ConfigureAwait(false);
        await WriteWithRetryAsync(batch.GetRange(half, batch.Count - half)).ConfigureAwait(false);
    }

    private async Task WriteAsync(List<EventLogEntry> batch)
    {
        var ct = _abort.Token;
        _systemId ??= await _store.GetOrCreateSystemAsync(
            Truncate(_options.AppName, 80), Truncate(_options.Environment, 20), Truncate(_options.HostName, 80), ct)
            .ConfigureAwait(false);

        var records = new List<EventLogRecord>(batch.Count);
        foreach (var entry in batch)
        {
            var actionKey = (entry.Action, entry.HttpMethod);
            if (!_actions.TryGetValue(actionKey, out var actionId))
                _actions[actionKey] = actionId = await _store.GetOrCreateActionAsync(entry.Action, entry.HttpMethod, ct).ConfigureAwait(false);

            int? userId = null;
            if (entry.User != null)
            {
                if (!_users.TryGetValue(entry.User, out var id))
                    _users[entry.User] = id = await _store.GetOrCreateUserAsync(entry.User, ct).ConfigureAwait(false);
                userId = id;
            }

            records.Add(new EventLogRecord(entry.TimeZ, entry.Level, entry.Ip, _systemId.Value, actionId, userId,
                entry.Message, entry.Details));
        }

        await _store.InsertAsync(records, ct).ConfigureAwait(false);
    }

    private void ReportDrops()
    {
        var dropped = Interlocked.Exchange(ref _dropped, 0);
        if (dropped == 0)
            return;

        _logger.LogWarning("Event log dropped {Count} events", dropped);

        // Carried into the next batch directly rather than queued: drops happen when the channel is full, so a
        // queued report would usually be dropped too. Skipped during shutdown, where the ILogger line above is all
        // there's time for.
        if (Volatile.Read(ref _disposed) == 0)
            _dropReport = CreateEntry(EventLevel.Warning, DroppedAction, $"{dropped} events were dropped", null, null,
                new { count = dropped }, null);
    }

    // ---- Normalization ----

    private string? SerializeDetails(object? details)
    {
        if (details == null)
            return null;

        string json;
        try
        {
            json = JsonSerializer.Serialize(details, details.GetType());
        }
        catch (Exception e)
        {
            return JsonSerializer.Serialize(new { serializationError = e.Message, type = details.GetType().FullName });
        }

        return json.Length <= _options.MaxDetailsLength
            ? json
            : JsonSerializer.Serialize(new { truncated = true, length = json.Length });
    }

    internal static string? NormalizeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        return Truncate(email.Trim().ToLowerInvariant(), MaxEmailLength);
    }

    private static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];

    private static DateTime Truncate(DateTime value, long ticks) => new(value.Ticks - value.Ticks % ticks, DateTimeKind.Utc);

    private readonly record struct QueueItem(EventLogEntry? Entry, TaskCompletionSource? Flush);

    /// <summary>Case-insensitive, like the <c>utf8mb4_0900_ai_ci</c> collation. Where the two still disagree
    /// (accents), the store's upsert returns the existing row, so two cache keys just share one ID.</summary>
    private sealed class ActionKeyComparer : IEqualityComparer<(string Name, string Method)>
    {
        public static readonly ActionKeyComparer Instance = new();

        public bool Equals((string Name, string Method) x, (string Name, string Method) y) =>
            StringComparer.OrdinalIgnoreCase.Equals(x.Name, y.Name) && StringComparer.OrdinalIgnoreCase.Equals(x.Method, y.Method);

        public int GetHashCode((string Name, string Method) obj) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Name), StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Method));
    }
}

/// <summary>An event as captured at the call site, before dimension IDs are resolved.</summary>
internal sealed record EventLogEntry(
    DateTime TimeZ, EventLevel Level, string Action, string HttpMethod, string? User, byte[]? Ip, string Message, string? Details)
{
    public int ApproximateSize => 64 + Action.Length + Message.Length + (User?.Length ?? 0) + (Details?.Length ?? 0);
}
