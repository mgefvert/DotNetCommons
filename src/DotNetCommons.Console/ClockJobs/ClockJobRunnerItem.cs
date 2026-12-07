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

/// Represents an individual job definition within the ClockJobRunner, encapsulating
/// the job's execution details, its schedule, and its current state.
internal class ClockJobRunnerItem
{
    private readonly Func<JobContext, Task>? _jobAction;
    private readonly Type? _jobType;

    private CancellationTokenSource? _cancellationTokenSource;

    public Task? RunningTask { get; private set; }
    public string Name { get; }
    public ClockSchedule Schedule { get; }
    public DateTime LastRun { get; private set; }

    public ClockJobRunnerItem(string name, Func<JobContext, Task> jobAction, ClockSchedule schedule, bool runImmediately)
    {
        _jobAction = jobAction;
        Name       = name;
        Schedule   = schedule;
        LastRun    = runImmediately ? DateTime.MinValue : DateTime.Now;
    }

    public ClockJobRunnerItem(string name, Type jobType, ClockSchedule schedule, bool runImmediately)
    {
        _jobType   = jobType;
        Name       = name;
        Schedule   = schedule;
        LastRun    = runImmediately ? DateTime.MinValue : DateTime.Now;
    }

    /// Determines whether the job is currently running or not; not running means either never started or run to completion or failure.
    public bool IsRunning()
    {
        lock (this)
            return RunningTask is { IsCompleted: false };
    }

    /// Determines whether the job should initiate execution based on its schedule and current state.
    public bool ShouldStart()
    {
        var resolution = Schedule switch
        {
            ClockSchedule.Daily          => TimeSpan.TicksPerDay,
            ClockSchedule.EveryHour      => TimeSpan.TicksPerHour,
            ClockSchedule.Every15Minutes => TimeSpan.TicksPerMinute * 15,
            ClockSchedule.Every5Minutes  => TimeSpan.TicksPerMinute * 5,
            ClockSchedule.EveryMinute    => TimeSpan.TicksPerMinute,
            ClockSchedule.Continuously   => 1,
            _                            => TimeSpan.TicksPerDay
        };

        return !IsRunning() && DateTime.Now.Truncate(resolution) != LastRun.Truncate(resolution);
    }

    /// <summary>
    /// Attempts to start the execution of the job if it is not already running. Initializes cancellation tokens, begins execution
    /// of the job on a separate task, and returns true if the job was successfully started.
    /// </summary>
    /// <param name="logger">An instance of <see cref="ILogger"/> used for logging events during job execution.</param>
    /// <param name="services">An instance of <see cref="IServiceProvider"/> that provides the required dependencies for the job.</param>
    /// <returns>Returns true if the job was successfully started; otherwise, returns false if the job is already running.</returns>
    public bool Start(ILogger<ClockJobRunner> logger, IServiceProvider services)
    {
        if (IsRunning())
            return false;

        lock (this)
        {
            _cancellationTokenSource = new CancellationTokenSource();
            RunningTask = Task.Run(() => TaskRunner(logger, services));
            return true;
        }
    }

    /// Stops the currently executing job if it is running, by canceling its associated cancellation token
    /// and waiting for the job to complete its execution.
    public Task Stop()
    {
        if (!IsRunning())
            return Task.CompletedTask;

        _cancellationTokenSource!.Cancel();
        return RunningTask!.WaitAsync(Timeout.InfiniteTimeSpan);
    }

    /// Executes the specified job logic in an asynchronous task and handles logging, lifecycle, and exception management for
    /// the job execution. Updates the job's last run time and captures its runtime duration.
    private async Task TaskRunner(ILogger<ClockJobRunner> logger, IServiceProvider services)
    {
        LastRun = DateTime.Now;
        var t0  = DateTime.UtcNow;
        logger.LogDebug("Starting job {name}", Name);
        try
        {
            await using var scope = services.CreateAsyncScope();

            var context = new JobContext(Name, scope.ServiceProvider, logger, _cancellationTokenSource!.Token);

            if (_jobAction != null)
                await _jobAction(context);
            else if (_jobType != null)
            {
                if (ActivatorUtilities.CreateInstance(scope.ServiceProvider, _jobType) is IClockJob job)
                    await job.Run(context);
                else
                    logger.LogError("Unable to start job {name}; created type {type} is not an IClockJob", Name, _jobType);
            }

            logger.LogDebug("Job {name} finished in {time}", Name, DateTime.UtcNow - t0);
        }
        catch (TaskCanceledException)
        {
            logger.LogWarning("Job {name} canceled after {time}", Name, DateTime.UtcNow - t0);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Exception occured in job {name}", Name);
        }
    }
}
