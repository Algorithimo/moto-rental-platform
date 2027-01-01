namespace MotorcycleRental.Application.DTOs.Motorcycle
{
    /// <summary>A motorcycle, as stored.</summary>
    /// <param name="Id">The id of the motorcycle, made by the API: the one the other operations ask for.</param>
    /// <param name="Identifier">The code the client chose for this motorcycle.</param>
    /// <param name="Year">The year of the motorcycle.</param>
    /// <param name="Model">The model.</param>
    /// <param name="Plate">The plate, in capital letters.</param>
    /// <param name="CreatedAt">When the motorcycle was registered, in UTC.</param>
    /// <param name="UpdatedAt">When the motorcycle was last changed, in UTC.</param>
    public record MotorcycleResponse(
        Guid Id,
        string Identifier,
        int Year,
        string Model,
        string Plate,
        DateTime CreatedAt,
        DateTime UpdatedAt
    );
}
