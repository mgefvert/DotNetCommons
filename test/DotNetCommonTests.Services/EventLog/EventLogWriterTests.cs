using System.Diagnostics;
using System.Net;
using DotNetCommons.Services;
using DotNetCommons.Services.EventLog;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace DotNetCommonTests.Services.EventLog;

[TestClass]
public class EventLogWriterTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    private FakeEventLogStore _store = null!;
    private readonly List<EventLogWriter> _writers = [];

    [TestInitialize]
    public void Setup()
    {
        _store = new FakeEventLogStore();
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        _store.Gate?.TrySetResult();
        foreach (var writer in _writers)
            await writer.DisposeAsync();
    }

    private EventLogWriter CreateWriter(Action<EventLogOptions>? configure = null, TimeProvider? time = null)
    {
        var options = new EventLogOptions
        {
            AppName            = "test-app",
            Environment        = "Test",
            HostName           = "test-host",
            FlushInterval      = TimeSpan.FromHours(1), // Tests flush explicitly unless they test the interval.
            MaxRetryDelay      = TimeSpan.FromMilliseconds(10),
            ShutdownTimeout    = TimeSpan.FromSeconds(5),
            FlushOnProcessExit = false
        };
        configure?.Invoke(options);

        var writer = new EventLogWriter(_store, options, NullLogger<EventLogWriter>.Instance, time ?? TimeProvider.System);
        _writers.Add(writer);
        return writer;
    }

    [TestMethod]
    public async Task Log_ThenFlush_WritesNormalizedRecord()
    {
        var time   = new TestTimeProvider(new DateTimeOffset(2026, 12, 7, 10, 30, 15, 789, TimeSpan.Zero));
        var writer = CreateWriter(time: time);

        writer.Log(EventLevel.Warning, "  /cases/{id}  ", "Case opened", user: "  Joe@Example.COM ",
            ip: IPAddress.Parse("192.168.1.10"), details: new { caseId = 42 }, httpMethod: "get");
        await writer.FlushAsync().WaitAsync(TestTimeout);

        var record = _store.Snapshot().Should().ContainSingle().Subject;
        record.TimeZ.Should().Be(new DateTime(2026, 12, 7, 10, 30, 15, DateTimeKind.Utc));
        record.Level.Should().Be(EventLevel.Warning);
        record.Message.Should().Be("Case opened");
        record.Details.Should().Be("""{"caseId":42}""");
        record.Ip.Should().Equal(IPAddress.Parse("192.168.1.10").MapToIPv6().GetAddressBytes());
        record.UserId.Should().NotBeNull();

        _store.Actions.Should().ContainKey("GET /cases/{id}");
        _store.Users.Should().ContainKey("joe@example.com");
    }

    [TestMethod]
    public async Task Log_WithoutUserOrIp_WritesNulls()
    {
        var writer = CreateWriter();

        writer.Info("ImportJob", "Imported 12 rows", user: " ");
        await writer.FlushAsync().WaitAsync(TestTimeout);

        var record = _store.Snapshot().Should().ContainSingle().Subject;
        record.UserId.Should().BeNull();
        record.Ip.Should().BeNull();
        record.Details.Should().BeNull();
        _store.Actions.Should().ContainKey("ImportJob");
    }

    [TestMethod]
    public void Log_WithEmptyAction_Throws()
    {
        var writer = CreateWriter();

        var act = () => writer.Info(" ", "message");

        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public async Task Log_TruncatesLongMessage()
    {
        var writer = CreateWriter();

        writer.Info("Action", new string('x', 300));
        await writer.FlushAsync().WaitAsync(TestTimeout);

        _store.Snapshot().Single().Message.Should().HaveLength(EventLogWriter.MaxMessageLength);
    }

    [TestMethod]
    public async Task Log_SerializesDetailsAtCallTime()
    {
        var writer  = CreateWriter();
        var details = new Dictionary<string, int> { ["count"] = 1 };

        writer.Info("Action", "message", details: details);
        details["count"] = 2;
        await writer.FlushAsync().WaitAsync(TestTimeout);

        _store.Snapshot().Single().Details.Should().Be("""{"count":1}""");
    }

    [TestMethod]
    public async Task Log_WithOversizedDetails_StoresMarker()
    {
        var writer = CreateWriter(o => o.MaxDetailsLength = 100);

        writer.Info("Action", "message", details: new { text = new string('x', 500) });
        await writer.FlushAsync().WaitAsync(TestTimeout);

        _store.Snapshot().Single().Details.Should().Contain("\"truncated\":true");
    }

    [TestMethod]
    public async Task Log_WithinInterval_WritesOneBatch()
    {
        var writer = CreateWriter(o => o.FlushInterval = TimeSpan.FromMilliseconds(200));

        writer.Info("A", "1");
        writer.Info("A", "2");
        writer.Info("A", "3");
        await _store.FirstInsert.Task.WaitAsync(TestTimeout);

        _store.InsertBatchSizes.Should().Equal(3);
    }

    [TestMethod]
    public async Task Log_MoreThanMaxBatchSize_SplitsIntoBatches()
    {
        var writer = CreateWriter(o => o.MaxBatchSize = 10);

        for (var i = 0; i < 25; i++)
            writer.Info("A", i.ToString());
        await writer.FlushAsync().WaitAsync(TestTimeout);

        _store.InsertBatchSizes.Should().Equal(10, 10, 5);
        _store.Snapshot().Select(r => r.Message).Should().Equal(Enumerable.Range(0, 25).Select(i => i.ToString()));
    }

    [TestMethod]
    public async Task Log_RepeatedDimensions_ResolvedOncePerProcess()
    {
        var writer = CreateWriter();

        writer.Info("Login", "1", user: "joe@example.com");
        await writer.FlushAsync().WaitAsync(TestTimeout);
        writer.Info("LOGIN", "2", user: "JOE@example.com");
        writer.Info("Login", "3", user: "ann@example.com");
        await writer.FlushAsync().WaitAsync(TestTimeout);

        _store.Calls["system"].Should().Be(1);
        _store.Calls["action"].Should().Be(1);
        _store.Calls["user"].Should().Be(2);
        _store.Snapshot().Select(r => r.ActionId).Distinct().Should().ContainSingle();
    }

    [TestMethod]
    public async Task Log_WhenBufferFull_DropsAndReportsCount()
    {
        _store.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writer = CreateWriter(o =>
        {
            o.Capacity     = 2;
            o.MaxBatchSize = 1;
        });

        writer.Info("A", "first");
        await _store.InsertStarted.Task.WaitAsync(TestTimeout); // The writer is now stuck on "first".

        for (var i = 0; i < 5; i++)
            writer.Info("A", $"queued-{i}");

        writer.PendingDropCount.Should().Be(3);

        _store.Gate.SetResult();
        await writer.FlushAsync().WaitAsync(TestTimeout);
        await writer.FlushAsync().WaitAsync(TestTimeout); // The drop report is queued after the first flush.

        var records = _store.Snapshot();
        records.Where(r => r.Level == EventLevel.Info).Select(r => r.Message).Should().Equal("first", "queued-0", "queued-1");
        records.Should().Contain(r => r.Level == EventLevel.Warning && r.Message == "3 events were dropped");
        _store.Actions.Should().ContainKey(EventLogWriter.DroppedAction);
        writer.PendingDropCount.Should().Be(0);
    }

    [TestMethod]
    public async Task Write_DuringOutage_RetriesUntilWritten()
    {
        _store.OutageAttempts = 3;
        var writer = CreateWriter();

        writer.Info("A", "survives");
        await writer.FlushAsync().WaitAsync(TestTimeout);

        _store.Snapshot().Should().ContainSingle(r => r.Message == "survives");
        _store.Calls["insert"].Should().Be(4);
    }

    [TestMethod]
    public async Task Write_WithBadRow_DropsOnlyThatRow()
    {
        _store.RejectMessage = "bad";
        var writer = CreateWriter();

        foreach (var message in new[] { "a", "b", "bad", "c", "d" })
            writer.Info("A", message);
        await writer.FlushAsync().WaitAsync(TestTimeout);

        _store.Snapshot().Select(r => r.Message).Should().Equal("a", "b", "c", "d");

        await writer.FlushAsync().WaitAsync(TestTimeout);
        _store.Snapshot().Should().Contain(r => r.Message == "1 events were dropped");
    }

    [TestMethod]
    public async Task LogAsync_ReturnsAfterWrite()
    {
        var writer = CreateWriter();

        await writer.LogAsync(EventLevel.Critical, "SamlLogin", "Signature invalid").WaitAsync(TestTimeout);

        _store.Snapshot().Should().ContainSingle(r => r.Level == EventLevel.Critical);
    }

    [TestMethod]
    public async Task DisposeAsync_DrainsBufferWithoutWaitingForInterval()
    {
        var writer = CreateWriter(); // One-hour interval.

        for (var i = 0; i < 3; i++)
            writer.Info("A", i.ToString());

        var watch = Stopwatch.StartNew();
        await writer.DisposeAsync().AsTask().WaitAsync(TestTimeout);

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
        _store.Snapshot().Should().HaveCount(3);
    }

    [TestMethod]
    public async Task DisposeAsync_WhenStoreHangs_GivesUpAfterShutdownTimeout()
    {
        _store.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writer = CreateWriter(o => o.ShutdownTimeout = TimeSpan.FromMilliseconds(200));

        writer.Info("A", "stuck");
        var flush = writer.FlushAsync();
        await _store.InsertStarted.Task.WaitAsync(TestTimeout);

        await writer.DisposeAsync().AsTask().WaitAsync(TestTimeout);

        var act = () => flush.WaitAsync(TestTimeout);
        await act.Should().ThrowAsync<OperationCanceledException>();
        _store.Snapshot().Should().BeEmpty();
    }

    [TestMethod]
    public async Task Log_AfterDispose_IsDroppedWithoutThrowing()
    {
        var writer = CreateWriter();
        await writer.DisposeAsync();

        writer.Info("A", "late");
        await writer.FlushAsync().WaitAsync(TestTimeout);

        writer.PendingDropCount.Should().Be(1);
        _store.Snapshot().Should().BeEmpty();
    }

    [TestMethod]
    public async Task Dispose_CalledTwice_IsSafe()
    {
        var writer = CreateWriter();
        writer.Info("A", "once");

        await writer.DisposeAsync();
        writer.Dispose();

        _store.Snapshot().Should().ContainSingle();
    }

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
