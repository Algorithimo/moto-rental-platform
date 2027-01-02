using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Application.DTOs.Rental
{
    /// <summary>A rental, as stored. The amounts are in reais; the dates are days, and their time of day has no meaning.</summary>
    /// <param name="Id">The id of the rental, made by the API: the one a simulation and a return ask for.</param>
    /// <param name="MotorcycleId">The id of the motorcycle.</param>
    /// <param name="MotorcycleModel">The model of that motorcycle.</param>
    /// <param name="MotorcyclePlate">The plate that motorcycle has now: one corrected after the return is the new one.</param>
    /// <param name="DriverId">The id of the driver.</param>
    /// <param name="Plan">The plan.</param>
    /// <param name="StartDate">The first day of the rental: the day after the rental was created, in the time zone {{businessTimeZone}}.</param>
    /// <param name="ExpectedEndDate">The day the motorcycle is expected back: the start date plus the days of the plan.</param>
    /// <param name="EndDate">The day the rental ended; null while it is active.</param>
    /// <param name="DailyRate">The price of a day in the plan.</param>
    /// <param name="TotalAmount">The price of the whole plan: the daily rate times the days of the plan. What was charged in the end is in finalAmount.</param>
    /// <param name="Status">Whether the rental is active.</param>
    /// <param name="ReturnDate">The day the motorcycle was returned; null while the rental is active.</param>
    /// <param name="PenaltyAmount">The penalty of an early return, 0 when there was none; null while the rental is active.</param>
    /// <param name="AdditionalAmount">The charge for the extra days of a late return, 0 when there was none; null while the rental is active.</param>
    /// <param name="FinalAmount">What was charged for the rental, penalty or extra days included; null while it is active.</param>
    /// <param name="PaymentStatus">How the payment of finalAmount is; null while the rental is active, and in one returned before the platform charged for it.</param>
    /// <param name="CreatedAt">When the rental was created, in UTC.</param>
    /// <param name="UpdatedAt">When the rental was last changed, in UTC.</param>
    public record RentalResponse(
        Guid Id,
        Guid MotorcycleId,
        string MotorcycleModel,
        string MotorcyclePlate,
        Guid DriverId,
        RentalPlan Plan,
        DateTime StartDate,
        DateTime ExpectedEndDate,
        DateTime? EndDate,
        decimal DailyRate,
        decimal TotalAmount,
        RentalStatus Status,
        DateTime? ReturnDate,
        decimal? PenaltyAmount,
        decimal? AdditionalAmount,
        decimal? FinalAmount,
        PaymentStatus? PaymentStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt
    );
}
