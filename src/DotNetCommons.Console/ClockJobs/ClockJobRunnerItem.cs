using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DotNetCommons.ClockJobs;

/// Represents the context for a job execution, providing necessary dependencies
/// and configurations such as service provider, logging interface, and cancellation token.
public record JobContext
{
    /// Represents the context for a job execution, providing necessary dependencies
    /// and configurations such as service provider, logging interface, and cancellation token.
    public JobContext(string name, IServiceProvider serviceProvider, ILogger logger, CancellationToken cancellationToken)
    {
        Name              = name;
        ServiceProvider   = serviceProvider;
        Logger            = logger;
        CancellationToken = cancellationToken;
    }

    /// The name of the job being executed.
    public string Name { get; init; }

    /// The service provider used to resolve dependencies for the job. This is always scoped for the job's execution.
    public IServiceProvider ServiceProvider { get; init; }

    /// The logger used for logging events during job execution.
    public ILogger Logger { get; init; }

    /// The cancellation token associated with the job's execution.
    public CancellationToken CancellationToken { get; init; }
}

internal class ClockJobRunnerItem
{
    private readonly Func<JobContext, Task>? _action;
    private readonly Type? _jobType;
    private readonly TimeSpan? _interval;
    private DateTime? _lastWindow;

    public string Name { get; }
    public bool IsContinuous => _interval is null;

    // The runner updates execution state under its lock.
    public CancellationTokenSource? Cancellation { get; set; }
    public Task? CancellationTask { get; set; }
    public Task? RunningTask { get; set; }

    public ClockJobRunnerItem(string name, Func<JobContext, Task>? action, Type? jobType, TimeSpan? interval,
        DateTime? initialTime)
    {
        Name = name;
        _action = action;
        _jobType = jobType;
        _interval = interval;
        if (interval is { } windowSize)
            _lastWindow = initialTime?.Truncate(windowSize.Ticks);
    }

    public void RebaseWindow(DateTime now)
    {
        if (_lastWindow is not null && _interval is { } interval)
            _lastWindow = now.Truncate(interval.Ticks);
    }

    public bool TryMarkStarted(DateTime now)
    {
        if (_interval is not { } interval)
            return true;

        var window = now.Truncate(interval.Ticks);
        if (window <= _lastWindow)
            return false;

        _lastWindow = window;
        return true;
    }

    public async Task Execute(ILogger<ClockJobRunner> logger, IServiceProvider services, TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var start = timeProvider.GetTimestamp();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogDebug("Starting job {Name}", Name);
            await ExecuteInScope(logger, services, cancellationToken).ConfigureAwait(false);
            logger.LogDebug("Job {Name} finished in {Elapsed}", Name, timeProvider.GetElapsedTime(start));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug("Job {Name} canceled after {Elapsed}", Name, timeProvider.GetElapsedTime(start));
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Exception occurred in job {Name}", Name);
        }
    }

    private async Task ExecuteInScope(ILogger<ClockJobRunner> logger, IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var scope = services.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var context = new JobContext(Name, scope.ServiceProvider, logger, cancellationToken);
            if (_action is not null)
            {
                await _action(context).ConfigureAwait(false);
                return;
            }

            var job = (IClockJob)ActivatorUtilities.CreateInstance(scope.ServiceProvider, _jobType!);
            try
            {
                await job.Run(context).ConfigureAwait(false);
            }
            finally
            {
                if (job is IAsyncDisposable asyncDisposable)
                    await asyncDisposable.DisposeAsync().ConfigureAwait(false);
                else if (job is IDisposable disposable)
                    disposable.Dispose();
            }
        }
    }
}
