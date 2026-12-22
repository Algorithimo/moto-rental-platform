using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Application.DTOs.Rental
{
    /// <summary>A plan as the driver sees it. The penalty is a percentage of the value of the unused days.</summary>
    public record RentalPlanResponse(
        RentalPlan Plan,
        int Days,
        decimal DailyRate,
        decimal TotalAmount,
        decimal EarlyReturnPenaltyPercent,
        decimal ExtraDayCharge
    );
}
