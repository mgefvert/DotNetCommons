namespace DotNetCommonTests.Console.ClockJobs;

internal sealed class ManualTimeProvider(DateTimeOffset now, TimeZoneInfo? timeZone = null) : TimeProvider
{
    private readonly object _lock = new();
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _now = now;
    private long _elapsedTicks;

    public override TimeZoneInfo LocalTimeZone => timeZone ?? TimeZoneInfo.Utc;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
            return _now;
    }

    public override long GetTimestamp()
    {
        lock (_lock)
            return _elapsedTicks;
    }

    public void SetUtcNow(DateTimeOffset value)
    {
        lock (_lock)
            _now = value;
    }

    public void Advance(TimeSpan elapsed)
    {
        List<ManualTimer> due;
        lock (_lock)
        {
            _now += elapsed;
            _elapsedTicks += elapsed.Ticks;
            due = _timers.Where(timer => timer.Due <= _elapsedTicks).ToList();
            foreach (var timer in due)
                timer.Due = timer.Period > TimeSpan.Zero ? _elapsedTicks + timer.Period.Ticks : null;
        }

        foreach (var timer in due)
            timer.Tick();
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        lock (_lock)
        {
            var timer = new ManualTimer(this, callback, state);
            _timers.Add(timer);
            timer.Change(dueTime, period);
            return timer;
        }
    }

    private sealed class ManualTimer(ManualTimeProvider clock, TimerCallback callback, object? state) : ITimer
    {
        public long? Due { get; set; }
        public TimeSpan Period { get; private set; }

        public void Tick() => callback(state);

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (clock._lock)
            {
                if (!clock._timers.Contains(this))
                    return false;

                Due = dueTime == Timeout.InfiniteTimeSpan ? null : clock._elapsedTicks + dueTime.Ticks;
                Period = period;
                return true;
            }
        }

        public void Dispose()
        {
            lock (clock._lock)
                clock._timers.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
