using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>
/// The pricing rules of a rental, by example. Scenarios in docs/issues/005-rental-pricing-tests/plan.md.
/// </summary>
public class RentalPricingTests
{
    private static readonly DateTime Start = new(2026, 3, 2);

    private static Rental RentalStartingOn(RentalPlan plan, DateTime start) =>
        Renting.Rental(plan, createdOn: start.AddDays(-1));

    private static DateTime March(int day) => new(2026, 3, day);

    [Theory]
    [InlineData(RentalPlan.Days7, 30, 210)]
    [InlineData(RentalPlan.Days15, 28, 420)]
    [InlineData(RentalPlan.Days30, 22, 660)]
    [InlineData(RentalPlan.Days45, 20, 900)]
    [InlineData(RentalPlan.Days50, 18, 900)]
    public void Each_plan_has_its_daily_rate_and_total(RentalPlan plan, int dailyRate, int total)
    {
        var rental = RentalStartingOn(plan, Start);

        Assert.Equal(dailyRate, rental.DailyRate);
        Assert.Equal(total, rental.TotalAmount);
    }

    [Theory]
    [InlineData(RentalPlan.Days7, 9)]
    [InlineData(RentalPlan.Days15, 17)]
    public void Expected_end_is_the_start_plus_the_days_of_the_plan(RentalPlan plan, int expectedEndDay)
    {
        var rental = RentalStartingOn(plan, Start);

        Assert.Equal(Start, rental.Period.StartDate);
        Assert.Equal(March(expectedEndDay), rental.Period.ExpectedEndDate);
    }

    [Fact]
    public void Early_return_on_the_7_day_plan_charges_days_used_plus_20_percent_of_the_unused()
    {
        var rental = RentalStartingOn(RentalPlan.Days7, Start);

        var result = rental.SimulateReturn(March(6));

        Assert.Equal(4, result.ActualDays);
        Assert.Equal(18m, result.PenaltyAmount);
        Assert.Equal(0m, result.AdditionalAmount);
        Assert.Equal(138m, result.FinalAmount);
    }

    [Fact]
    public void Early_return_on_the_15_day_plan_charges_days_used_plus_40_percent_of_the_unused()
    {
        var rental = RentalStartingOn(RentalPlan.Days15, Start);

        var result = rental.SimulateReturn(March(12));

        Assert.Equal(10, result.ActualDays);
        Assert.Equal(56m, result.PenaltyAmount);
        Assert.Equal(336m, result.FinalAmount);
    }

    [Theory]
    [InlineData(RentalPlan.Days30, 20, 440)]
    [InlineData(RentalPlan.Days45, 35, 700)]
    [InlineData(RentalPlan.Days50, 40, 720)]
    public void Early_return_on_the_30_45_and_50_day_plans_has_no_penalty(RentalPlan plan, int daysUsed, int finalAmount)
    {
        var rental = RentalStartingOn(plan, Start);

        var result = rental.SimulateReturn(Start.AddDays(daysUsed));

        Assert.Equal(0m, result.PenaltyAmount);
        Assert.Equal(finalAmount, result.FinalAmount);
    }

    [Fact]
    public void Return_on_the_expected_day_charges_the_total_of_the_plan()
    {
        var rental = RentalStartingOn(RentalPlan.Days7, Start);

        var result = rental.SimulateReturn(March(9));

        Assert.Equal(0m, result.PenaltyAmount);
        Assert.Equal(0m, result.AdditionalAmount);
        Assert.Equal(210m, result.FinalAmount);
    }

    [Theory]
    [InlineData(RentalPlan.Days7, 7 + 2, 100, 310)]
    [InlineData(RentalPlan.Days50, 50 + 1, 50, 950)]
    public void Late_return_adds_50_for_each_extra_day(RentalPlan plan, int daysUntilReturn, int additional, int finalAmount)
    {
        var rental = RentalStartingOn(plan, Start);

        var result = rental.SimulateReturn(Start.AddDays(daysUntilReturn));

        Assert.Equal(0m, result.PenaltyAmount);
        Assert.Equal(additional, result.AdditionalAmount);
        Assert.Equal(finalAmount, result.FinalAmount);
    }

    /// <summary>Plan, base, penalty and final of one day used. Table of docs/milestone-1/257-first-day-charge/plan.md.</summary>
    public static TheoryData<RentalPlan, decimal, decimal, decimal> OneDayUsed => new()
    {
        { RentalPlan.Days7, 30m, 36m, 66m },
        { RentalPlan.Days15, 28m, 156.80m, 184.80m },
        { RentalPlan.Days30, 22m, 0m, 22m },
        { RentalPlan.Days45, 20m, 0m, 20m },
        { RentalPlan.Days50, 18m, 0m, 18m },
    };

    [Theory]
    [MemberData(nameof(OneDayUsed))]
    public void Return_on_the_first_day_is_charged_as_one_day_used(RentalPlan plan, decimal baseAmount, decimal penalty, decimal final)
    {
        var rental = RentalStartingOn(plan, Start);

        var simulated = rental.SimulateReturn(Start);
        rental.ProcessReturn(Start, today: Start);

        Assert.Equal(1, simulated.ActualDays);
        Assert.Equal(baseAmount, simulated.BaseAmount);
        Assert.Equal(penalty, simulated.PenaltyAmount);
        Assert.Equal(0m, simulated.AdditionalAmount);
        Assert.Equal(final, simulated.FinalAmount);
        Assert.Equal(penalty, rental.PenaltyAmount);
        Assert.Equal(final, rental.FinalAmount);
        Assert.Equal(Start, rental.ReturnDate);
    }

    [Theory]
    [MemberData(nameof(OneDayUsed))]
    public void Return_on_the_second_day_costs_what_it_did(RentalPlan plan, decimal baseAmount, decimal penalty, decimal final)
    {
        var rental = RentalStartingOn(plan, Start);

        var result = rental.SimulateReturn(Start.AddDays(1));

        Assert.Equal(1, result.ActualDays);
        Assert.Equal(baseAmount, result.BaseAmount);
        Assert.Equal(penalty, result.PenaltyAmount);
        Assert.Equal(final, result.FinalAmount);
    }

    /// <summary>Final amount two days after the start, a day before the expected end, on it and a day after it.</summary>
    [Theory]
    [InlineData(RentalPlan.Days7, 90, 186, 210, 260)]
    [InlineData(RentalPlan.Days15, 201.60, 403.20, 420, 470)]
    [InlineData(RentalPlan.Days30, 44, 638, 660, 710)]
    [InlineData(RentalPlan.Days45, 40, 880, 900, 950)]
    [InlineData(RentalPlan.Days50, 36, 882, 900, 950)]
    public void Return_after_the_second_day_costs_what_it_did(
        RentalPlan plan, decimal twoDaysIn, decimal dayBeforeEnd, decimal onTheEnd, decimal dayAfter)
    {
        var rental = RentalStartingOn(plan, Start);
        var days = (int)plan;

        foreach (var (daysUsed, final) in new[] { (2, twoDaysIn), (days - 1, dayBeforeEnd), (days, onTheEnd), (days + 1, dayAfter) })
        {
            var result = rental.SimulateReturn(Start.AddDays(daysUsed));

            Assert.Equal(final, result.FinalAmount);
            Assert.Equal(final, result.BaseAmount + result.PenaltyAmount + result.AdditionalAmount);
        }
    }

    [Fact]
    public void A_simulation_does_not_change_the_rental()
    {
        var rental = RentalStartingOn(RentalPlan.Days7, Start);

        rental.SimulateReturn(March(11));

        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Null(rental.ReturnDate);
        Assert.Null(rental.FinalAmount);
    }

    [Fact]
    public void A_rental_is_returned_only_once()
    {
        var rental = RentalStartingOn(RentalPlan.Days7, Start);
        rental.ProcessReturn(March(9), today: March(9));

        var again = Assert.Throws<InvalidDomainOperationException>(() => rental.ProcessReturn(March(9), today: March(9)));
        var simulated = Assert.Throws<InvalidDomainOperationException>(() => rental.SimulateReturn(March(9)));

        Assert.Equal("Rental is not active", again.Message);
        Assert.Equal("Rental is not active", simulated.Message);
    }

    [Fact]
    public void Return_before_the_start_is_refused_and_nothing_is_recorded()
    {
        var rental = RentalStartingOn(RentalPlan.Days7, Start);

        var simulated = Assert.Throws<InvalidDomainOperationException>(() => rental.SimulateReturn(March(1)));
        var processed = Assert.Throws<InvalidDomainOperationException>(() => rental.ProcessReturn(March(1), today: March(1)));

        Assert.Equal("Return date cannot be before the rental start date", simulated.Message);
        Assert.Equal("Return date cannot be before the rental start date", processed.Message);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Null(rental.ReturnDate);
        Assert.Null(rental.FinalAmount);
    }

    [Fact]
    public void A_processed_return_is_recorded_with_its_end_date()
    {
        var rental = RentalStartingOn(RentalPlan.Days7, Start);

        rental.ProcessReturn(March(11), today: March(11));

        Assert.Equal(RentalStatus.Completed, rental.Status);
        Assert.Equal(March(11), rental.ReturnDate);
        Assert.Equal(March(11), rental.Period.EndDate);
        Assert.Equal(0m, rental.PenaltyAmount);
        Assert.Equal(100m, rental.AdditionalAmount);
        Assert.Equal(310m, rental.FinalAmount);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(23, 30)]
    public void A_rental_starts_on_the_day_after_it_is_created(int hour, int minute)
    {
        var createdOn = new DateTime(2026, 3, 1, hour, minute, 0);

        var rental = Renting.Rental(RentalPlan.Days7, createdOn: createdOn);

        Assert.Equal(March(2), rental.Period.StartDate);
        Assert.Equal(March(9), rental.Period.ExpectedEndDate);
    }

    [Fact]
    public void The_dates_of_a_rental_carry_no_time_zone_even_when_the_clock_is_local()
    {
        var createdOn = new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Local);

        var rental = Renting.Rental(RentalPlan.Days7, createdOn: createdOn);

        Assert.Equal(DateTimeKind.Unspecified, rental.Period.StartDate.Kind);
        Assert.Equal(DateTimeKind.Unspecified, rental.Period.ExpectedEndDate.Kind);
        Assert.Equal(March(2), rental.Period.StartDate);
    }

    [Theory]
    [InlineData(RentalPlan.Days7, 4, 120)]
    [InlineData(RentalPlan.Days7, 7, 210)]
    [InlineData(RentalPlan.Days7, 9, 210)]
    [InlineData(RentalPlan.Days15, 10, 280)]
    [InlineData(RentalPlan.Days15, 18, 420)]
    public void The_base_amount_is_what_is_charged_at_the_daily_rate(RentalPlan plan, int daysUntilReturn, int baseAmount)
    {
        var rental = RentalStartingOn(plan, Start);

        var result = rental.SimulateReturn(Start.AddDays(daysUntilReturn));

        Assert.Equal(baseAmount, result.BaseAmount);
        Assert.Equal(result.FinalAmount, result.BaseAmount + result.PenaltyAmount + result.AdditionalAmount);
    }
}
