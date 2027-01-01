namespace MotorcycleRental.Application.DTOs.Rental
{
    /// <summary>The return of a motorcycle.</summary>
    /// <param name="ReturnDate">The day the motorcycle is returned, as yyyy-MM-dd: not before the start date nor before today, and not after the last day accepted, which is the expected end or, when the rental is already late, today.</param>
    public record ProcessReturnRequest(
        DateTime? ReturnDate
    );
}
