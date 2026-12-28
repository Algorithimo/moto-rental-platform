using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Application.DTOs.Driver
{
    /// <summary>The data of a driver who signs up.</summary>
    /// <param name="Identifier">A code chosen by the client for this driver, of at most 50 characters. It belongs to one driver only.</param>
    /// <param name="Name">The full name, from 3 to 200 characters.</param>
    /// <param name="CNPJ">The CNPJ, the Brazilian company number: 14 digits from 0 to 9, not all the same, with or without punctuation. It belongs to one driver only.</param>
    /// <param name="BirthDate">The date of birth, as yyyy-MM-dd. The driver is 18 or older, and at most 100, on the day of the sign-up in the time zone {{businessTimeZone}}.</param>
    /// <param name="CNHNumber">The number of the CNH, the Brazilian driving licence: 11 digits from 0 to 9, with or without punctuation. It belongs to one driver only.</param>
    /// <param name="CNHType">The category of the licence. Only a driver with category A or AB can rent.</param>
    public record CreateDriverRequest(
        string Identifier,
        string Name,
        string CNPJ,
        DateTime? BirthDate,
        string CNHNumber,
        CNHType? CNHType
    );
}