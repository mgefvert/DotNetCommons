using System.Net;
using DotNetCommons.Security;
using DotNetCommons.Services;
using DotNetCommons.Services.EventLog;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MySql.Data.MySqlClient;

namespace DotNetCommonTests.Services.EventLog;

/// <summary>
/// Integration tests against a real MySQL server, because the get-or-create race and the NULL-in-unique-key trap
/// only exist there. Each run creates a uniquely named database from <c>Schema/tables</c> and drops it afterwards.
/// Uses the mysql_config_editor login path in <c>DOTNETCOMMONS_TEST_MYSQL</c> (default <c>root.local</c>), and is
/// skipped when that login path doesn't exist or the server is unreachable.
/// </summary>
[TestClass, TestCategory("MySql")]
public class MySqlEventLogStoreTests
{
    // Parents before children, because logs has foreign keys to the others.
    private static readonly string[] SchemaFiles = ["logs_actions.sql", "logs_systems.sql", "logs_users.sql", "logs.sql"];

    private static string? _serverConnectionString;
    private static string? _connectionString;
    private static string? _skipReason;
    private static string _database = "";

    [ClassInitialize]
    public static async Task ClassInitialize(TestContext _)
    {
        var loginPath = Environment.GetEnvironmentVariable("DOTNETCOMMONS_TEST_MYSQL") ?? "root.local";
        try
        {
            _serverConnectionString = new MySqlCnfReader().GetConnectionString(loginPath);
        }
        catch (Exception e)
        {
            _skipReason = $"Can't read MySQL login paths: {e.Message}";
            return;
        }

        if (_serverConnectionString == null)
        {
            _skipReason = $"MySQL login path '{loginPath}' not found.";
            return;
        }

        _database = $"commonservices_test_{Guid.NewGuid():N}"[..40];
        try
        {
            await ExecuteAsync(_serverConnectionString, $"CREATE DATABASE `{_database}`");
        }
        catch (MySqlException e)
        {
            _skipReason = $"MySQL server unavailable: {e.Message}";
            return;
        }

        _connectionString = $"{_serverConnectionString}; Database={_database}";
        var schemaDir = Path.Combine(FindRepositoryRoot(), "src", "DotNetCommons.Services", "Schema", "tables");
        foreach (var file in SchemaFiles)
            await ExecuteAsync(_connectionString, await File.ReadAllTextAsync(Path.Combine(schemaDir, file)));
    }

    [ClassCleanup]
    public static async Task ClassCleanup()
    {
        if (_connectionString != null)
            await ExecuteAsync(_serverConnectionString!, $"DROP DATABASE IF EXISTS `{_database}`");
    }

    [TestInitialize]
    public void Setup()
    {
        if (_skipReason != null)
            Assert.Inconclusive(_skipReason);
    }

    private static MySqlEventLogStore CreateStore() => new(() => new MySqlConnection(_connectionString));

    [TestMethod]
    public async Task GetOrCreateUser_ConcurrentFromManyProcesses_CreatesOneRow()
    {
        // Separate store instances stand in for separate processes: no shared cache, separate connections.
        var stores = Enumerable.Range(0, 8).Select(_ => CreateStore()).ToArray();

        var ids = await Task.WhenAll(Enumerable.Range(0, 40)
            .Select(i => Task.Run(() => stores[i % stores.Length].GetOrCreateUserAsync("stampede@example.com", default))));

        ids.Distinct().Should().ContainSingle();
        (await ScalarAsync("SELECT COUNT(*) FROM logs_users WHERE email = 'stampede@example.com'")).Should().Be(1);
    }

    [TestMethod]
    public async Task GetOrCreateAction_WithoutHttpMethod_ConcurrentCreatesOneRow()
    {
        // With a nullable httpMethod, MySQL's unique key allows duplicate (name, NULL) rows. The schema uses ''.
        var stores = Enumerable.Range(0, 8).Select(_ => CreateStore()).ToArray();

        var ids = await Task.WhenAll(Enumerable.Range(0, 40)
            .Select(i => Task.Run(() => stores[i % stores.Length].GetOrCreateActionAsync("NightlyImport", "", default))));

        ids.Distinct().Should().ContainSingle();
        (await ScalarAsync("SELECT COUNT(*) FROM logs_actions WHERE actionName = 'NightlyImport'")).Should().Be(1);
    }

    [TestMethod]
    public async Task GetOrCreateAction_DistinguishesHttpMethod()
    {
        var store = CreateStore();

        var get  = await store.GetOrCreateActionAsync("/cases/{id}", "GET", default);
        var post = await store.GetOrCreateActionAsync("/cases/{id}", "POST", default);
        var none = await store.GetOrCreateActionAsync("/cases/{id}", "", default);

        new[] { get, post, none }.Distinct().Should().HaveCount(3);
        (await store.GetOrCreateActionAsync("/cases/{id}", "GET", default)).Should().Be(get);
    }

    [TestMethod]
    public async Task GetOrCreateSystem_ReturnsSameIdForSameTriple()
    {
        var store = CreateStore();

        var first  = await store.GetOrCreateSystemAsync("billing", "Test", "host-1", default);
        var second = await store.GetOrCreateSystemAsync("billing", "Test", "host-1", default);
        var other  = await store.GetOrCreateSystemAsync("billing", "Test", "host-2", default);

        second.Should().Be(first);
        other.Should().NotBe(first);
    }

    [TestMethod]
    public async Task InsertAsync_RoundTripsAllColumns()
    {
        var store    = CreateStore();
        var systemId = await store.GetOrCreateSystemAsync("roundtrip", "Test", "host", default);
        var actionId = await store.GetOrCreateActionAsync("RoundTrip", "", default);
        var userId   = await store.GetOrCreateUserAsync("roundtrip@example.com", default);
        var time     = new DateTime(2026, 12, 7, 12, 0, 1, DateTimeKind.Utc);
        var ip       = IPAddress.Parse("10.1.2.3").MapToIPv6().GetAddressBytes();

        await store.InsertAsync([
            new EventLogRecord(time, EventLevel.Error, ip, systemId, actionId, userId, "with everything", """{"a": 1}"""),
            new EventLogRecord(time, EventLevel.Info, null, systemId, actionId, null, "with nothing", null)
        ], default);

        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            "SELECT timeZ, level, ip, userId, message, details FROM logs WHERE systemId = @s ORDER BY id", connection);
        command.Parameters.AddWithValue("@s", systemId);
        await using var reader = await command.ExecuteReaderAsync();

        (await reader.ReadAsync()).Should().BeTrue();
        reader.GetDateTime(0).Should().Be(time);
        reader.GetByte(1).Should().Be((byte)EventLevel.Error);
        ((byte[])reader[2]).Should().Equal(ip);
        reader.GetInt32(3).Should().Be(userId);
        reader.GetString(4).Should().Be("with everything");
        reader.GetString(5).Should().Be("""{"a": 1}""");

        (await reader.ReadAsync()).Should().BeTrue();
        reader.IsDBNull(2).Should().BeTrue();
        reader.IsDBNull(3).Should().BeTrue();
        reader.IsDBNull(5).Should().BeTrue();
    }

    [TestMethod]
    public async Task Writer_EndToEnd_WritesBurstInBatches()
    {
        var options = new EventLogOptions
        {
            AppName            = "end-to-end",
            Environment        = "Test",
            HostName           = "host",
            MaxBatchSize       = 1000,
            FlushOnProcessExit = false
        };

        await using (var writer = new EventLogWriter(CreateStore(), options, NullLogger<EventLogWriter>.Instance, TimeProvider.System))
        {
            for (var i = 0; i < 2500; i++)
                writer.Info("Burst", $"event {i}", user: $"user{i % 7}@example.com", ip: IPAddress.Loopback,
                    details: new { i });
        }

        (await ScalarAsync("""
            SELECT COUNT(*) FROM logs l JOIN logs_systems s ON s.id = l.systemId WHERE s.appName = 'end-to-end'
            """)).Should().Be(2500);
        (await ScalarAsync("SELECT COUNT(*) FROM logs_users WHERE email LIKE 'user_@example.com'")).Should().Be(7);
    }

    private static async Task<long> ScalarAsync(string sql)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "DotNetCommons.slnx")))
                return dir.FullName;

        throw new InvalidOperationException("Can't find the repository root (DotNetCommons.slnx).");
    }
}
