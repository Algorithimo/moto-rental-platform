using MotorcycleRental.Application.Common;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

public class ClockTests
{
    [Fact]
    public void Today_is_the_day_in_the_time_zone_of_the_clock_not_the_UTC_day()
    {
        var threeHoursBehind = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(-3), "test", "test");
        var oneInTheMorningUtc = new DateTimeOffset(2030, 1, 1, 1, 0, 0, TimeSpan.Zero);

        var today = new FixedClock(oneInTheMorningUtc, threeHoursBehind).Today();

        Assert.Equal(new DateTime(2029, 12, 31), today);
        Assert.Equal(DateTimeKind.Unspecified, today.Kind);
    }
}
