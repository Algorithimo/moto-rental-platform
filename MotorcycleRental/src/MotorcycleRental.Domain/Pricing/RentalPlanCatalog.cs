using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.Domain.Pricing
{
    /// <summary>The single source of the daily rates, the early return penalty and the charge per extra day.</summary>
    public static class RentalPlanCatalog
    {
        /// <summary>Charged for each day after the end of the plan, in every plan.</summary>
        private const decimal ExtraDayCharge = 50m;

        public static IReadOnlyList<RentalPlanTerms> All { get; } =
        [
            // The penalty is a share of the value of the unused days; plans with no penalty specified have none
            new(RentalPlan.Days7, DailyRate: 30m, EarlyReturnPenaltyRate: 0.20m, ExtraDayCharge),
            new(RentalPlan.Days15, DailyRate: 28m, EarlyReturnPenaltyRate: 0.40m, ExtraDayCharge),
            new(RentalPlan.Days30, DailyRate: 22m, EarlyReturnPenaltyRate: 0m, ExtraDayCharge),
            new(RentalPlan.Days45, DailyRate: 20m, EarlyReturnPenaltyRate: 0m, ExtraDayCharge),
            new(RentalPlan.Days50, DailyRate: 18m, EarlyReturnPenaltyRate: 0m, ExtraDayCharge)
        ];

        public static RentalPlanTerms For(RentalPlan plan) =>
            All.FirstOrDefault(t => t.Plan == plan)
                ?? throw new BusinessRuleException("RENTAL_INVALID", "Invalid rental plan");
    }
}
