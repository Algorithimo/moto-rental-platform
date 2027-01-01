namespace MotorcycleRental.Application.DTOs.Rental
{
    /// <summary>What a return on a day would cost, in reais. Nothing was stored.</summary>
    /// <param name="ReturnDate">The day of the return that was simulated.</param>
    /// <param name="TotalDays">The days used: from the start date to the day of the return, at least 1.</param>
    /// <param name="DailyRate">The price of a day in the plan.</param>
    /// <param name="BaseAmount">What is charged at the daily rate: the days used on an early return, the days of the plan otherwise.</param>
    /// <param name="PenaltyAmount">The penalty over the unused days of an early return; 0 when there is none.</param>
    /// <param name="AdditionalAmount">The charge for the extra days of a late return; 0 when there is none.</param>
    /// <param name="FinalAmount">What would be charged: the base, the penalty and the extra days together.</param>
    /// <param name="Message">The same in one sentence.</param>
    public record RentalReturnSimulationResponse(
        DateTime ReturnDate,
        int TotalDays,
        decimal DailyRate,
        decimal BaseAmount,
        decimal PenaltyAmount,
        decimal AdditionalAmount,
        decimal FinalAmount,
        string? Message
    );
}
