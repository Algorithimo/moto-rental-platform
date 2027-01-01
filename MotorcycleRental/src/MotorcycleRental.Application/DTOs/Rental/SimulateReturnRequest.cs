namespace MotorcycleRental.Application.DTOs.Rental
{
    /// <summary>The day of a return to be simulated.</summary>
    /// <param name="ReturnDate">The day the motorcycle would be returned, as yyyy-MM-dd: the start date of the rental or a later day.</param>
    public record SimulateReturnRequest(
        DateTime? ReturnDate
    );
}
