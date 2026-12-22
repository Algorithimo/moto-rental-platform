namespace MotorcycleRental.UnitTests.Support;

/// <summary>A clock that always tells the same instant, in the time zone given (UTC when none is).</summary>
internal sealed class FixedClock(DateTimeOffset utcNow, TimeZoneInfo? zone = null) : TimeProvider
{
    public static FixedClock On(int year, int month, int day) =>
        new(new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero));

    public override DateTimeOffset GetUtcNow() => utcNow;

    public override TimeZoneInfo LocalTimeZone => zone ?? TimeZoneInfo.Utc;
}
