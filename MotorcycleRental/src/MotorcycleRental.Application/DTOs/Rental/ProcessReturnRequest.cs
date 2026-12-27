namespace MotorcycleRental.Application.DTOs.Rental
{
    /// <summary>The return of a motorcycle.</summary>
    /// <param name="ReturnDate">The day the motorcycle is returned, as yyyy-MM-dd: the start date of the rental or a later day.</param>
    public record ProcessReturnRequest(
        DateTime? ReturnDate
    );
}