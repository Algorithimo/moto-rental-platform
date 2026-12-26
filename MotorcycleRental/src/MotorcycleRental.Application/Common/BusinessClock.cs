namespace MotorcycleRental.Application.Common
{
    /// <summary>
    /// The clock of a machine read in the time zone of the business: the instants, the timestamps and the timers are
    /// the ones of the machine; the local day, asked by <see cref="ClockExtensions.Today"/>, is the one of the business.
    /// </summary>
    public sealed class BusinessClock(TimeProvider machine, TimeZoneInfo businessZone) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => businessZone;

        public override DateTimeOffset GetUtcNow() => machine.GetUtcNow();

        public override long TimestampFrequency => machine.TimestampFrequency;

        public override long GetTimestamp() => machine.GetTimestamp();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            machine.CreateTimer(callback, state, dueTime, period);
    }
}
