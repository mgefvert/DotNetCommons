using Microsoft.Extensions.Logging;

namespace DotNetCommons.ClockJobs;

public enum ClockSchedule
{
    Daily,
    EveryHour,
    Every15Minutes,
    Every5Minutes,
    EveryMinute,
    Continuously
}

/// <summary>
/// Class responsible for scheduling and executing periodic jobs based on a clock schedule. Works well as a Singleton in an application.
/// </summary>
/// <remarks>
/// Calendar jobs follow the clock's local time. When a check observes the clock moving backward, jobs that
/// already have a schedule window resume at the next boundary on the new timeline.
/// Missed windows are not replayed. Jobs with a continuous schedule are eligible at each check when idle.
/// </remarks>
public class ClockJobRunner : IDisposable, IAsyncDisposable
{
    private readonly ILogger<ClockJobRunner> _logger;
    private readonly IServiceProvider _services;
    private readonly TimeProvider _timeProvider;
    private readonly PeriodicTimer _timer;
    private readonly Task _schedulerTask;
    private readonly object _lock = new();
    private readonly List<ClockJobRunnerItem> _jobs = [];
    private readonly HashSet<ClockJobRunnerItem> _running = [];
    private bool _schedulerEnabled = true;
    private DateTime? _lastLocalTime;
    private Task? _stopTask;

    /// Whether the job scheduler is enabled or not. If disabled, jobs will have to be checked manually by calling <see cref="Run"/>.
    public bool SchedulerEnabled
    {
        get
        {
            lock (_lock)
                return _schedulerEnabled && _stopTask is null;
        }
        set
        {
            lock (_lock)
                _schedulerEnabled = value;
        }
    }

    public ClockJobRunner(ILogger<ClockJobRunner> logger, IServiceProvider serviceProvider)
        : this(logger, serviceProvider, TimeProvider.System)
    {
    }

    public ClockJobRunner(ILogger<ClockJobRunner> logger, IServiceProvider serviceProvider, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(serviceProvider);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _logger = logger;
        _services = serviceProvider;
        _timeProvider = timeProvider;
        _timer = new PeriodicTimer(TimeSpan.FromSeconds(5), timeProvider);
        _schedulerTask = RunScheduler();
    }

    /// Releases all resources used by the ClockJobRunner instance and stops any running jobs. If jobs are still in progress,
    /// this method waits for their completion before disposing.
    public void Dispose()
    {
        StopAll().GetAwaiter().GetResult();
    }

    /// <summary>
    /// Stops the scheduler and waits asynchronously for active jobs to finish.
    /// </summary>
    public ValueTask DisposeAsync() => new(StopAll());

    /// <summary>
    /// Adds a new job to the ClockJobRunner instance with the specified parameters.
    /// </summary>
    /// <param name="name">The name of the job. Multiple jobs can share a name.</param>
    /// <param name="job">The function representing the job logic to be executed. This function accepts a <see cref="JobContext"/>
    /// parameter that contains a logger, service provider, cancellation token, etc; and runs asynchronously.</param>
    /// <param name="schedule">The schedule specifying when the job should run. </param>
    /// <param name="runImmediately">Whether the job is eligible at the first scheduler check. Otherwise, a calendar job
    /// waits for the next local schedule window.</param>
    public void AddJob(string name, Func<JobContext, Task> job, ClockSchedule schedule, bool runImmediately)
    {
        ArgumentNullException.ThrowIfNull(job);
        AddJob(name, job, null, GetInterval(schedule), runImmediately);
    }

    /// <summary>
    /// Adds a new job to the ClockJobRunner instance with the specified parameters. The generic Type must be an IClockJob.
    /// </summary>
    /// <param name="name">The name of the job. Multiple jobs can share a name.</param>
    /// <param name="schedule">The schedule specifying when the job should run. </param>
    /// <param name="runImmediately">Whether the job is eligible at the first scheduler check. Otherwise, a calendar job
    /// waits for the next local schedule window.</param>
    public void AddJob<T>(string name, ClockSchedule schedule, bool runImmediately)
        where T : IClockJob
    {
        AddJob(name, null, typeof(T), GetInterval(schedule), runImmediately);
    }

    /// <summary>
    /// Adds a job on a positive interval aligned to local clock boundaries.
    /// Set <paramref name="runImmediately"/> to make it eligible at the first check.
    /// </summary>
    /// <remarks>Boundaries are multiples of <paramref name="interval"/> measured from <see cref="DateTime.MinValue"/>.</remarks>
    public void AddIntervalJob(string name, Func<JobContext, Task> job, TimeSpan interval, bool runImmediately)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        AddJob(name, job, null, interval, runImmediately);
    }

    /// <summary>
    /// Adds a typed job on a positive interval aligned to local clock boundaries.
    /// Set <paramref name="runImmediately"/> to make it eligible at the first check.
    /// </summary>
    /// <remarks>Boundaries are multiples of <paramref name="interval"/> measured from <see cref="DateTime.MinValue"/>.</remarks>
    public void AddIntervalJob<T>(string name, TimeSpan interval, bool runImmediately)
        where T : IClockJob
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        AddJob(name, null, typeof(T), interval, runImmediately);
    }

    private static TimeSpan? GetInterval(ClockSchedule schedule) => schedule switch
    {
        ClockSchedule.EveryHour => TimeSpan.FromHours(1),
        ClockSchedule.Every15Minutes => TimeSpan.FromMinutes(15),
        ClockSchedule.Every5Minutes => TimeSpan.FromMinutes(5),
        ClockSchedule.EveryMinute => TimeSpan.FromMinutes(1),
        ClockSchedule.Continuously => null,
        _ => TimeSpan.FromDays(1)
    };

    private void AddJob(string name, Func<JobContext, Task>? action, Type? jobType, TimeSpan? interval, bool runImmediately)
    {
        lock (_lock)
        {
            if (_stopTask is not null)
                throw new InvalidOperationException("The clock job runner has stopped.");

            var now = ObserveLocalTime();
            _jobs.Add(new ClockJobRunnerItem(name, action, jobType, interval, runImmediately ? null : now));
        }
    }

    private DateTime ObserveLocalTime()
    {
        var now = _timeProvider.GetLocalNow().DateTime;
        if (now < _lastLocalTime)
        {
            foreach (var job in _jobs)
                job.RebaseWindow(now);
        }

        _lastLocalTime = now;
        return now;
    }

    private async Task RunScheduler()
    {
        while (await _timer.WaitForNextTickAsync().ConfigureAwait(false))
            StartDueJobs(automatic: true, waitForCompletion: false);
    }

    private Task[] StartDueJobs(bool automatic, bool waitForCompletion)
    {
        lock (_lock)
        {
            if (_stopTask is not null || automatic && !_schedulerEnabled)
                return [];

            var now = ObserveLocalTime();
            var tasks = waitForCompletion ? new List<Task>() : null;
            foreach (var job in _jobs)
            {
                if (_running.Contains(job) || !job.TryMarkStarted(now))
                    continue;

                var cancellation = new CancellationTokenSource();
                job.Cancellation = cancellation;
                _running.Add(job);
                job.RunningTask = Task.Run(() => RunJob(job, cancellation));
                if (!job.IsContinuous)
                    tasks?.Add(job.RunningTask);
            }

            return tasks?.ToArray() ?? [];
        }
    }

    private async Task RunJob(ClockJobRunnerItem job, CancellationTokenSource cancellation)
    {
        try
        {
            await job.Execute(_logger, _services, _timeProvider, cancellation.Token).ConfigureAwait(false);
        }
        finally
        {
            Task? callbacks;
            lock (_lock)
            {
                // Once execution ends, no new caller can cancel this source.
                job.Cancellation = null;
                callbacks = job.CancellationTask;
            }

            try
            {
                if (callbacks is not null)
                    await callbacks.ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Cancellation callback failed for job {Name}", job.Name);
            }
            finally
            {
                cancellation.Dispose();
                lock (_lock)
                {
                    job.CancellationTask = null;
                    job.RunningTask = null;
                    _running.Remove(job);
                }
            }
        }
    }

    /// <summary>
    /// Removes matching jobs from the schedule. Active executions are allowed to finish.
    /// </summary>
    public void RemoveJob(string name)
    {
        lock (_lock)
            _jobs.RemoveAll(x => x.Name == name);
    }

    /// <summary>
    /// Force a manual check to see if any jobs should start. Does not guarantee that any jobs will actually start. Waits for
    /// the completion of those tasks up until the given timeout period.
    /// </summary>
    /// <remarks>
    /// This is useful if you want to make sure that the initialization tasks for an application have completed before moving on.
    /// </remarks>
    /// <param name="timeout">How long to wait for these jobs, or <see cref="Timeout.InfiniteTimeSpan"/> to wait forever.
    /// A timeout leaves the jobs running.</param>
    /// <param name="waitForCompletion">Wait for the started jobs to complete. Note that this will not consider any job with the
    /// ClockSchedule.Continuously setting.</param>
    public async Task Run(TimeSpan timeout, bool waitForCompletion)
    {
        var tasks = StartDueJobs(automatic: false, waitForCompletion);
        if (tasks.Length != 0)
            await Task.WhenAll(tasks).WaitAsync(timeout, _timeProvider).ConfigureAwait(false);
    }

    /// Requests cancellation of active executions with the specified name and waits for them to finish.
    /// Future schedule windows remain eligible.
    public Task Stop(string name)
    {
        lock (_lock)
            return Task.WhenAll(_running.Where(job => job.Name == name).Select(RequestCancellation));
    }

    private static Task RequestCancellation(ClockJobRunnerItem job)
    {
        if (job.Cancellation is { } cancellation)
            job.CancellationTask ??= cancellation.CancelAsync();

        return job.RunningTask!;
    }

    /// <summary>
    /// Stops all jobs managed by the ClockJobRunner and halts the timer used for scheduling. Ensures that any running jobs are
    /// gracefully stopped by waiting for their completion before returning control.
    /// </summary>
    /// <remarks>
    /// Once StopAll() has been called, this will permanently disable the internal scheduler and no jobs will be started again.
    /// Cancellation is cooperative. Call this from outside the jobs being stopped.
    /// </remarks>
    public Task StopAll()
    {
        lock (_lock)
        {
            if (_stopTask is not null)
                return _stopTask;

            _jobs.Clear();
            var tasks = _running.Select(RequestCancellation).Append(_schedulerTask).ToArray();
            _stopTask = Task.Run(async () =>
            {
                _timer.Dispose();
                await Task.WhenAll(tasks).ConfigureAwait(false);
            });
            return _stopTask;
        }
    }

    /// <summary>
    /// Stops the runner and allows the caller to cancel the wait for shutdown.
    /// Shutdown continues after the caller stops waiting.
    /// </summary>
    public Task StopAll(CancellationToken cancellationToken) => StopAll().WaitAsync(cancellationToken);
}
