using DotNetCommons.ClockJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DotNetCommonTests.Console.ClockJobs;

[TestClass]
public class ClockJobRunnerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 21, 59, 59, TimeSpan.Zero);
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(5);

    [TestMethod]
    [DataRow(ClockSchedule.Daily)]
    [DataRow(ClockSchedule.EveryHour)]
    [DataRow(ClockSchedule.Every15Minutes)]
    [DataRow(ClockSchedule.Every5Minutes)]
    [DataRow(ClockSchedule.EveryMinute)]
    public async Task CalendarJobsResumeAtTheNextLocalBoundaryAfterClockRollback(ClockSchedule schedule)
    {
        var timeZone = TimeZoneInfo.CreateCustomTimeZone("Test +02", TimeSpan.FromHours(2), "Test +02", "Test +02");
        var clock = new ManualTimeProvider(Start, timeZone);
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var runner = new ClockJobRunner(NullLogger<ClockJobRunner>.Instance, services, clock)
        {
            SchedulerEnabled = false
        };
        var runs = 0;
        runner.AddJob("calendar", _ =>
        {
            runs++;
            return Task.CompletedTask;
        }, schedule, runImmediately: false);

        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual(0, runs);
        clock.Advance(TimeSpan.FromSeconds(1));
        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual(1, runs);

        clock.SetUtcNow(Start.AddDays(-2));
        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual(1, runs);

        clock.Advance(TimeSpan.FromSeconds(1));
        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual(2, runs);
        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual(2, runs);
    }

    [TestMethod]
    public async Task CustomIntervalUsesTheSameClockBoundariesForDelegateAndTypedJobs()
    {
        var clock = new ManualTimeProvider(Start);
        var delegateRuns = 0;
        var typedRuns = 0;
        var registrations = new ServiceCollection();
        registrations.AddSingleton<Action>(() => Interlocked.Increment(ref typedRuns));
        await using var services = registrations.BuildServiceProvider();
        await using var runner = new ClockJobRunner(NullLogger<ClockJobRunner>.Instance, services, clock)
        {
            SchedulerEnabled = false
        };

        var interval = TimeSpan.FromMinutes(2);
        runner.AddIntervalJob("delegate", _ =>
        {
            Interlocked.Increment(ref delegateRuns);
            return Task.CompletedTask;
        }, interval, runImmediately: false);
        runner.AddIntervalJob<IntervalJob>("typed", interval, runImmediately: false);

        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual((0, 0), (delegateRuns, typedRuns));

        clock.Advance(TimeSpan.FromSeconds(1));
        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual((1, 1), (delegateRuns, typedRuns));

        clock.Advance(TimeSpan.FromMinutes(1));
        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual((1, 1), (delegateRuns, typedRuns));

        clock.Advance(TimeSpan.FromMinutes(1));
        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual((2, 2), (delegateRuns, typedRuns));
    }

    [TestMethod]
    public async Task CustomIntervalMustBePositive()
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var runner = new ClockJobRunner(NullLogger<ClockJobRunner>.Instance, services,
            new ManualTimeProvider(Start));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            runner.AddIntervalJob("delegate", _ => Task.CompletedTask, TimeSpan.Zero, runImmediately: true));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            runner.AddIntervalJob<IntervalJob>("typed", TimeSpan.FromMinutes(-1), runImmediately: true));
    }

    [TestMethod]
    public async Task AutomaticAndManualChecksDoNotOverlapExecutionsOfTheSameJob()
    {
        var clock = new ManualTimeProvider(Start);
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var runner = new ClockJobRunner(NullLogger<ClockJobRunner>.Instance, services, clock);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var runs = 0;
        runner.AddJob("continuous", async context =>
        {
            Interlocked.Increment(ref runs);
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, context.CancellationToken);
        }, ClockSchedule.Continuously, runImmediately: true);

        clock.Advance(TimeSpan.FromSeconds(5));
        await started.Task.WaitAsync(TestTimeout);
        await runner.Run(Timeout.InfiniteTimeSpan, waitForCompletion: true).WaitAsync(TestTimeout);
        await runner.StopAll().WaitAsync(TestTimeout);

        Assert.AreEqual(1, Volatile.Read(ref runs));
    }

    [TestMethod]
    public async Task RunWaitsForFiniteJobsButReturnsWhileContinuousJobsAreRunning()
    {
        var clock = new ManualTimeProvider(Start);
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var runner = new ClockJobRunner(NullLogger<ClockJobRunner>.Instance, services, clock)
        {
            SchedulerEnabled = false
        };
        var finite = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var continuous = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        runner.AddJob("finite", context => finite.Task.WaitAsync(context.CancellationToken),
            ClockSchedule.Daily, runImmediately: true);
        runner.AddJob("continuous", async context =>
        {
            continuous.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, context.CancellationToken);
        }, ClockSchedule.Continuously, runImmediately: true);

        var run = runner.Run(Timeout.InfiniteTimeSpan, waitForCompletion: true);
        await continuous.Task.WaitAsync(TestTimeout);
        Assert.IsFalse(run.IsCompleted);

        finite.SetResult();
        await run.WaitAsync(TestTimeout);
    }

    [TestMethod]
    public async Task RunTimeoutUsesTheInjectedClockAndLeavesTheJobRunning()
    {
        var clock = new ManualTimeProvider(Start);
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var runner = new ClockJobRunner(NullLogger<ClockJobRunner>.Instance, services, clock);
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        runner.AddJob("slow", async context =>
        {
            started.SetResult(context.CancellationToken);
            await Task.Delay(Timeout.InfiniteTimeSpan, context.CancellationToken);
        }, ClockSchedule.Daily, runImmediately: true);

        var run = runner.Run(TimeSpan.FromSeconds(2), waitForCompletion: true);
        var token = await started.Task.WaitAsync(TestTimeout);
        clock.Advance(TimeSpan.FromSeconds(2));

        Assert.AreSame(run, await Task.WhenAny(run, Task.Delay(TestTimeout)));
        await Assert.ThrowsExactlyAsync<TimeoutException>(() => run);
        Assert.IsFalse(token.IsCancellationRequested);
    }

    [TestMethod]
    public async Task StopAllSharesShutdownAndWaitsForRemovedJobs()
    {
        var clock = new ManualTimeProvider(Start);
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var runner = new ClockJobRunner(NullLogger<ClockJobRunner>.Instance, services, clock);
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dispatches = 0;
        runner.AddJob("remove", async context =>
        {
            using var registration = context.CancellationToken.Register(() => canceled.TrySetResult());
            started.SetResult(context.CancellationToken);
            await release.Task.WaitAsync(TestTimeout);
        }, ClockSchedule.Continuously, runImmediately: true);

        await runner.Run(TestTimeout, waitForCompletion: false);
        var token = await started.Task.WaitAsync(TestTimeout);
        runner.RemoveJob("remove");
        await runner.Run(TestTimeout, waitForCompletion: false);
        Assert.IsFalse(token.IsCancellationRequested);
        runner.AddJob("pending", _ =>
        {
            Interlocked.Increment(ref dispatches);
            return Task.CompletedTask;
        }, ClockSchedule.Daily, runImmediately: true);

        var stop = runner.DisposeAsync().AsTask();
        try
        {
            Assert.AreSame(stop, runner.StopAll());
            await canceled.Task.WaitAsync(TestTimeout);
            Assert.IsFalse(stop.IsCompleted);
            Assert.IsFalse(runner.SchedulerEnabled);

            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => runner.StopAll(cancellation.Token));

            runner.SchedulerEnabled = true;
            clock.Advance(TimeSpan.FromSeconds(5));
            await runner.Run(TestTimeout, waitForCompletion: true);
            Assert.ThrowsExactly<InvalidOperationException>(() => runner.AddJob("late", _ => Task.CompletedTask,
                ClockSchedule.Daily, runImmediately: true));
        }
        finally
        {
            release.TrySetResult();
        }

        await stop.WaitAsync(TestTimeout);
        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual(0, Volatile.Read(ref dispatches));
    }

    [TestMethod]
    public async Task StopByNameCancelsTheActiveRunAndAllowsTheNextWindow()
    {
        var clock = new ManualTimeProvider(Start);
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var runner = new ClockJobRunner(NullLogger<ClockJobRunner>.Instance, services, clock)
        {
            SchedulerEnabled = false
        };
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var runs = 0;
        runner.AddJob("restart", async context =>
        {
            if (++runs == 1)
            {
                started.SetResult(context.CancellationToken);
                await Task.Delay(Timeout.InfiniteTimeSpan, context.CancellationToken);
            }
        }, ClockSchedule.EveryMinute, runImmediately: true);

        await runner.Run(TestTimeout, waitForCompletion: false);
        var firstToken = await started.Task.WaitAsync(TestTimeout);
        await runner.Stop("restart").WaitAsync(TestTimeout);
        Assert.IsTrue(firstToken.IsCancellationRequested);

        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual(1, runs);
        clock.Advance(TimeSpan.FromSeconds(1));
        await runner.Run(TestTimeout, waitForCompletion: true);
        Assert.AreEqual(2, runs);
    }

    [TestMethod]
    public async Task TypedJobIsDisposedBeforeItsScopeEvenWhenItFails()
    {
        var events = new List<string>();
        var registrations = new ServiceCollection();
        registrations.AddScoped(_ => new ScopedDependency(events));
        await using var services = registrations.BuildServiceProvider();
        await using var runner = new ClockJobRunner(NullLogger<ClockJobRunner>.Instance, services,
            new ManualTimeProvider(Start));
        runner.AddJob<FailingJob>("typed", ClockSchedule.Daily, runImmediately: true);

        await runner.Run(TestTimeout, waitForCompletion: true).WaitAsync(TestTimeout);

        CollectionAssert.AreEqual(new[] { "run", "job disposed", "scope disposed" }, events);
    }

    private sealed class IntervalJob(Action onRun) : IClockJob
    {
        public Task Run(JobContext context)
        {
            onRun();
            return Task.CompletedTask;
        }
    }

    private sealed class ScopedDependency(List<string> events) : IAsyncDisposable
    {
        public List<string> Events => events;

        public ValueTask DisposeAsync()
        {
            events.Add("scope disposed");
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FailingJob(ScopedDependency dependency) : IClockJob, IAsyncDisposable, IDisposable
    {
        public Task Run(JobContext context)
        {
            dependency.Events.Add("run");
            throw new InvalidOperationException("Job failed.");
        }

        public async ValueTask DisposeAsync()
        {
            await Task.Yield();
            dependency.Events.Add("job disposed");
        }

        public void Dispose() => dependency.Events.Add("synchronous disposal");
    }
}
