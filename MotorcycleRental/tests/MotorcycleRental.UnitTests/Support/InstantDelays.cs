namespace MotorcycleRental.UnitTests.Support;

/// <summary>
/// A clock whose timers fire at once. It records each wait it was asked for, so a test can say how long the code
/// meant to wait without waiting.
/// </summary>
internal sealed class InstantDelays : TimeProvider
{
    public List<TimeSpan> Waits { get; } = [];

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        new InstantTimer(this, base.CreateTimer(callback, state, Instant(dueTime), period));

    private TimeSpan Instant(TimeSpan dueTime)
    {
        if (dueTime == Timeout.InfiniteTimeSpan) return dueTime;
        lock (Waits) Waits.Add(dueTime);
        return TimeSpan.Zero;
    }

    private sealed class InstantTimer(InstantDelays clock, ITimer timer) : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => timer.Change(clock.Instant(dueTime), period);
        public void Dispose() => timer.Dispose();
        public ValueTask DisposeAsync() => timer.DisposeAsync();
    }
}
