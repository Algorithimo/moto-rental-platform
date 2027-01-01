namespace MotorcycleRental.Application.DTOs.Motorcycle
{
    /// <summary>The data of a motorcycle to register.</summary>
    /// <param name="Identifier">A code chosen by the client for this motorcycle, of at most 50 characters.</param>
    /// <param name="Year">The year of the motorcycle, from 1900 to next year.</param>
    /// <param name="Model">The model, of at most 100 characters.</param>
    /// <param name="Plate">The plate, as ABC1234 or ABC1D23, in any case and with or without spaces around it; it is kept in capital letters. It belongs to one motorcycle only.</param>
    public record CreateMotorcycleRequest(
        string Identifier,
        int? Year,
        string Model,
        string Plate
    );
}
