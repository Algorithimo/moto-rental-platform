using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Domain.Entities;

namespace MotorcycleRental.Application.Mappings
{
    public static class DriverMappingExtensions
    {
        public static DriverResponse ToResponse(this Driver driver)
        {
            return new DriverResponse(
                driver.Id,
                driver.Identifier,
                driver.Name,
                driver.CNPJ.Value,
                driver.BirthDate,
                driver.CNH.Number,
                driver.CNHType,
                // the record has the name in the storage, which is private: the client gets the address that checks who asks
                driver.CNHImageUrl is null ? null : $"/api/drivers/{driver.Id}/cnh-image",
                driver.CNHImageUrl is not null,
                driver.CreatedAt,
                driver.UpdatedAt
            );
        }
    }
}
