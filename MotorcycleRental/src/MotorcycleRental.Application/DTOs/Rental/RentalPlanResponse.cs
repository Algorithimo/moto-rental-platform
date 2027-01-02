using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Application.DTOs.Rental
{
    /// <summary>A plan as the driver sees it. The penalty is a percentage of the value of the unused days.</summary>
    /// <param name="Plan">The name of the plan: the one a rental is created with.</param>
    /// <param name="Days">How many days the plan has.</param>
    /// <param name="DailyRate">The price of a day, in reais.</param>
    /// <param name="TotalAmount">The price of the whole plan, in reais: the daily rate times the days.</param>
    /// <param name="EarlyReturnPenaltyPercent">On a return before the expected end, the percentage of the value of the unused days that is charged; 0 when the plan has no penalty.</param>
    /// <param name="ExtraDayCharge">On a return after the expected end, what is charged for each extra day, in reais.</param>
    /// <param name="StartDate">The first day of a rental of this plan created today: the day after, in the time zone {{businessTimeZone}}.</param>
    /// <param name="ExpectedEndDate">The day that rental is expected back: the start date plus the days of the plan.</param>
    public record RentalPlanResponse(
        RentalPlan Plan,
        int Days,
        decimal DailyRate,
        decimal TotalAmount,
        decimal EarlyReturnPenaltyPercent,
        decimal ExtraDayCharge,
        DateTime StartDate,
        DateTime ExpectedEndDate
    );
}
