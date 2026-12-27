namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>A clock in UTC that tells the instant the test last gave it, so time passes without a wait.</summary>
internal sealed class MovableClock(DateTime utcNow) : TimeProvider
{
    public DateTime UtcNow { get; set; } = utcNow;

    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(UtcNow, DateTimeKind.Utc));

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
