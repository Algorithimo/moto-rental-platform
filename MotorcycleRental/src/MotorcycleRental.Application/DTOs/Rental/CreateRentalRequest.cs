using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Application.DTOs.Rental
{
    /// <summary>Who rents which motorcycle, and for how long. The start date is not chosen: it is the day after the rental is created.</summary>
    /// <param name="DriverId">The id of the driver, from the answer of the sign-up.</param>
    /// <param name="MotorcycleId">The id of a motorcycle with no active rental, from the list of the available ones.</param>
    /// <param name="Plan">The plan, by its name.</param>
    public record CreateRentalRequest(
        Guid? DriverId,
        Guid? MotorcycleId,
        RentalPlan? Plan
    );
}
