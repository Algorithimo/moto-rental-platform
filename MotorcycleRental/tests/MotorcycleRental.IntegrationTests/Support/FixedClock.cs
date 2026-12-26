namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>A clock that always tells the same instant, in the time zone given (UTC when none is).</summary>
internal sealed class FixedClock(DateTimeOffset utcNow, TimeZoneInfo? zone = null) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;

    public override TimeZoneInfo LocalTimeZone => zone ?? TimeZoneInfo.Utc;
}
