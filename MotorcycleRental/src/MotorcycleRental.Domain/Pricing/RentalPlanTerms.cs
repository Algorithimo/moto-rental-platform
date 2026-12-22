using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Domain.Pricing
{
    /// <summary>
    /// What one plan costs and what it charges on a return off the plan. The price list of the business,
    /// read by the rental calculation and by whoever shows the plans.
    /// </summary>
    public record RentalPlanTerms(
        RentalPlan Plan,
        decimal DailyRate,
        decimal EarlyReturnPenaltyRate,
        decimal ExtraDayCharge)
    {
        public int Days => (int)Plan;

        public decimal TotalAmount => DailyRate * Days;
    }
}
