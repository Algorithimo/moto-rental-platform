using System.Globalization;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.ValueObjects;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>The two dates of a rental made on a day: it starts on the next one and ends after the days of the plan (#36).</summary>
public class RentalPeriodTests
{
    [Theory]
    [InlineData(RentalPlan.Days7, "2030-06-18")]
    [InlineData(RentalPlan.Days15, "2030-06-26")]
    [InlineData(RentalPlan.Days30, "2030-07-11")]
    [InlineData(RentalPlan.Days45, "2030-07-26")]
    [InlineData(RentalPlan.Days50, "2030-07-31")]
    public void A_plan_made_today_starts_tomorrow_and_ends_after_its_days(RentalPlan plan, string end)
    {
        var period = RentalPeriod.Of(plan, new DateTime(2030, 6, 10));

        Assert.Equal((new DateTime(2030, 6, 11), DateTime.Parse(end, CultureInfo.InvariantCulture)), (period.StartDate, period.ExpectedEndDate));
    }

    [Theory]
    [InlineData("2030-06-10T00:00:00", "2030-06-11", "2030-06-18")]
    [InlineData("2030-06-10T23:59:59", "2030-06-11", "2030-06-18")] // the time of day does not count
    [InlineData("2030-06-30T12:00:00", "2030-07-01", "2030-07-08")] // the change of month
    [InlineData("2030-12-31T12:00:00", "2031-01-01", "2031-01-08")] // of year
    [InlineData("2032-02-28T12:00:00", "2032-02-29", "2032-03-07")] // 29 February
    public void The_dates_are_days_of_the_calendar(string createdOn, string start, string end)
    {
        var period = RentalPeriod.Of(RentalPlan.Days7, DateTime.Parse(createdOn, CultureInfo.InvariantCulture));

        Assert.Equal((DateTime.Parse(start, CultureInfo.InvariantCulture), DateTime.Parse(end, CultureInfo.InvariantCulture)), (period.StartDate, period.ExpectedEndDate));
    }
}
