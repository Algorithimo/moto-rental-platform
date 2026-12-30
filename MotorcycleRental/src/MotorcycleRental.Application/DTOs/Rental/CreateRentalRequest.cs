using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Application.DTOs.Rental
{
    /// <summary>Which motorcycle, and for how long. Who rents is the person who signed in. The start date is not chosen: it is the day after the rental is created.</summary>
    /// <param name="MotorcycleId">The id of a motorcycle with no active rental, from the list of the available ones.</param>
    /// <param name="Plan">The plan, by its name.</param>
    public record CreateRentalRequest(
        Guid? MotorcycleId,
        RentalPlan? Plan
    );
}
