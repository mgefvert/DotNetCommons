namespace DotNetCommons.Services.EventLog;

public class EventLogOptions
{
    /// <summary>The application writing the events (<c>logs_systems.appName</c>).</summary>
    public required string AppName { get; set; }

    /// <summary>Defaults to <c>DOTNET_ENVIRONMENT</c>, then <c>ASPNETCORE_ENVIRONMENT</c>, then "Production",
    /// matching the generic host.</summary>
    public string Environment { get; set; } =
        System.Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ??
        System.Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ??
        "Production";

    public string HostName { get; set; } = System.Environment.MachineName;

    /// <summary>Maximum number of buffered events. Further events are dropped (and counted) until there is room.</summary>
    public int Capacity { get; set; } = 100_000;

    /// <summary>How long the writer collects events after the first one arrives before writing a batch.</summary>
    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Maximum rows per INSERT. Each row has 8 parameters; MySQL allows 65,535 per statement.</summary>
    public int MaxBatchSize { get; set; } = 1000;

    /// <summary>Approximate maximum payload per INSERT, to stay well under <c>max_allowed_packet</c>.</summary>
    public int MaxBatchBytes { get; set; } = 4 * 1024 * 1024;

    /// <summary>Serialized details larger than this are replaced with a small marker object.</summary>
    public int MaxDetailsLength { get; set; } = 64 * 1024;

    /// <summary>Upper bound for the exponential back-off while the database is unreachable.</summary>
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long disposal waits for the buffer to drain before giving up on the remaining events.</summary>
    public TimeSpan ShutdownTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Flush on <see cref="AppDomain.ProcessExit"/> and unhandled exceptions, as a fallback for hosts
    /// that don't dispose their service provider. Best effort, bounded by <see cref="ShutdownTimeout"/>.</summary>
    public bool FlushOnProcessExit { get; set; } = true;
}
