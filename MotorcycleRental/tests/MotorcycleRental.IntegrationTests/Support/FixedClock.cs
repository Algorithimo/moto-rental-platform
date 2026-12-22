namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>A clock that always tells the same instant, in UTC.</summary>
internal sealed class FixedClock(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
