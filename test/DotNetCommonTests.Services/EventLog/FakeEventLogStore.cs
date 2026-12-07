using System.Collections.Concurrent;
using DotNetCommons.Services.EventLog;

namespace DotNetCommonTests.Services.EventLog;

/// <summary>
/// In-memory store. Tests can make it unavailable, reject specific rows, or stall inserts behind a gate.
/// </summary>
internal sealed class FakeEventLogStore : IEventLogStore
{
    private readonly object _lock = new();
    private readonly Dictionary<string, int> _systems = new();
    private readonly Dictionary<string, int> _actions = new();
    private readonly Dictionary<string, int> _users = new();
    private int _failedPings;

    public List<EventLogRecord> Records { get; } = [];
    public List<int> InsertBatchSizes { get; } = [];
    public ConcurrentDictionary<string, int> Calls { get; } = new();

    /// <summary>Remaining number of insert attempts that fail as an outage (ping also fails meanwhile).</summary>
    public int OutageAttempts { get; set; }

    /// <summary>Rows with this message make the whole insert fail while the database stays reachable.</summary>
    public string? RejectMessage { get; set; }

    /// <summary>If set, inserts wait for it. <see cref="InsertStarted"/> fires when the first insert is waiting.</summary>
    public TaskCompletionSource? Gate { get; set; }

    public TaskCompletionSource InsertStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource FirstInsert { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public IReadOnlyDictionary<string, int> Actions { get { lock (_lock) return new Dictionary<string, int>(_actions); } }
    public IReadOnlyDictionary<string, int> Users { get { lock (_lock) return new Dictionary<string, int>(_users); } }

    public Task<int> GetOrCreateSystemAsync(string appName, string environment, string hostName, CancellationToken cancellationToken) =>
        Task.FromResult(GetOrCreate(_systems, $"{appName}|{environment}|{hostName}", "system"));

    public Task<int> GetOrCreateActionAsync(string actionName, string httpMethod, CancellationToken cancellationToken) =>
        Task.FromResult(GetOrCreate(_actions, $"{httpMethod} {actionName}".Trim(), "action"));

    public Task<int> GetOrCreateUserAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult(GetOrCreate(_users, email, "user"));

    public async Task InsertAsync(IReadOnlyList<EventLogRecord> records, CancellationToken cancellationToken)
    {
        Calls.AddOrUpdate("insert", 1, (_, n) => n + 1);

        if (Gate != null)
        {
            InsertStarted.TrySetResult();
            await Gate.Task.WaitAsync(cancellationToken);
        }

        lock (_lock)
        {
            if (OutageAttempts > 0)
            {
                OutageAttempts--;
                _failedPings++; // The ping that follows a failure sees the outage too.
                throw new InvalidOperationException("Simulated outage");
            }

            if (RejectMessage != null && records.Any(r => r.Message == RejectMessage))
                throw new InvalidOperationException("Simulated bad row");

            Records.AddRange(records);
            InsertBatchSizes.Add(records.Count);
        }

        FirstInsert.TrySetResult();
    }

    public Task<bool> PingAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (_failedPings == 0)
                return Task.FromResult(true);

            _failedPings--;
            return Task.FromResult(false);
        }
    }

    public EventLogRecord[] Snapshot()
    {
        lock (_lock)
            return Records.ToArray();
    }

    private int GetOrCreate(Dictionary<string, int> table, string key, string kind)
    {
        Calls.AddOrUpdate(kind, 1, (_, n) => n + 1);
        lock (_lock)
        {
            if (!table.TryGetValue(key, out var id))
                table[key] = id = table.Count + 1;
            return id;
        }
    }
}
