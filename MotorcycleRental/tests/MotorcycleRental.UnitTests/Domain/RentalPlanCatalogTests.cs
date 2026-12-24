using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Pricing;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>
/// The catalogue of plans and the calculation of a rental read the same terms: what the driver is shown is what is charged.
/// </summary>
public class RentalPlanCatalogTests
{
    private static readonly DateTime Start = new(2026, 3, 2);

    private static Rental RentalOf(RentalPlan plan) =>
        Renting.Rental(plan, createdOn: Start.AddDays(-1));

    [Fact]
    public void The_catalogue_lists_the_five_plans_in_order_of_days()
    {
        var plans = RentalPlanCatalog.All.Select(p => p.Plan).ToArray();

        Assert.Equal([RentalPlan.Days7, RentalPlan.Days15, RentalPlan.Days30, RentalPlan.Days45, RentalPlan.Days50], plans);
    }

    [Fact]
    public void Every_plan_of_the_enum_is_in_the_catalogue()
    {
        var all = Enum.GetValues<RentalPlan>();

        Assert.Equal(all.Order(), RentalPlanCatalog.All.Select(p => p.Plan).Order());
    }

    [Theory]
    [InlineData(RentalPlan.Days7, 7, 30, 0.20)]
    [InlineData(RentalPlan.Days15, 15, 28, 0.40)]
    [InlineData(RentalPlan.Days30, 30, 22, 0)]
    [InlineData(RentalPlan.Days45, 45, 20, 0)]
    [InlineData(RentalPlan.Days50, 50, 18, 0)]
    public void Each_plan_has_its_days_daily_rate_and_penalty_rate(RentalPlan plan, int days, double dailyRate, double penaltyRate)
    {
        var terms = RentalPlanCatalog.For(plan);

        Assert.Equal(days, terms.Days);
        Assert.Equal((decimal)dailyRate, terms.DailyRate);
        Assert.Equal((decimal)penaltyRate, terms.EarlyReturnPenaltyRate);
        Assert.Equal(50m, terms.ExtraDayCharge);
    }

    [Theory]
    [InlineData(RentalPlan.Days7)]
    [InlineData(RentalPlan.Days15)]
    [InlineData(RentalPlan.Days30)]
    [InlineData(RentalPlan.Days45)]
    [InlineData(RentalPlan.Days50)]
    public void A_rental_is_priced_with_the_terms_of_the_catalogue(RentalPlan plan)
    {
        var terms = RentalPlanCatalog.For(plan);
        var rental = RentalOf(plan);

        Assert.Equal(terms.DailyRate, rental.DailyRate);
        Assert.Equal(terms.TotalAmount, rental.TotalAmount);

        // Back after 1 day: all the other days are unused and pay the penalty rate of the catalogue
        var early = rental.SimulateReturn(Start.AddDays(1));
        Assert.Equal((terms.Days - 1) * terms.DailyRate * terms.EarlyReturnPenaltyRate, early.PenaltyAmount);

        // Back 2 days late: each extra day costs what the catalogue says
        var late = rental.SimulateReturn(Start.AddDays(terms.Days + 2));
        Assert.Equal(2 * terms.ExtraDayCharge, late.AdditionalAmount);
    }

    [Fact]
    public void A_plan_that_is_not_in_the_catalogue_is_refused()
    {
        var error = Assert.Throws<MotorcycleRental.Domain.Exceptions.BusinessRuleException>(() => RentalPlanCatalog.For((RentalPlan)99));

        Assert.Equal("Invalid rental plan", error.Message);
    }
}
