using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Application.DTOs.Driver
{
    /// <summary>A driver, as stored.</summary>
    /// <param name="Id">The id of the driver, made by the API: the one the other operations ask for.</param>
    /// <param name="Identifier">The code of the driver, made by the API: the id. A driver who signed up before the API made it keeps the one that was chosen.</param>
    /// <param name="Name">The full name.</param>
    /// <param name="CNPJ">The company number, digits only.</param>
    /// <param name="BirthDate">The date of birth; the time of day has no meaning.</param>
    /// <param name="CNHNumber">The number of the driving licence, digits only.</param>
    /// <param name="CNHType">The category of the driving licence.</param>
    /// <param name="CNHImageUrl">Where the photo of the licence is stored; null until one is sent. The API does not serve the photo at this address.</param>
    /// <param name="CreatedAt">When the driver signed up, in UTC.</param>
    /// <param name="UpdatedAt">When the driver was last changed, in UTC.</param>
    public record DriverResponse(
        Guid Id,
        string Identifier,
        string Name,
        string CNPJ,
        DateTime BirthDate,
        string CNHNumber,
        CNHType CNHType,
        string? CNHImageUrl,
        DateTime CreatedAt,
        DateTime UpdatedAt
    );
}