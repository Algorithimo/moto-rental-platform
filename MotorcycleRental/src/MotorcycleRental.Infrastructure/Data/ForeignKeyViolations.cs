using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.Infrastructure.Data
{
    /// <summary>
    /// What a client is told when the database refuses a save because of a foreign key of the rentals: another request
    /// rented the motorcycle being deleted, or deleted what is being rented. The message is the one the service gives
    /// when the requests come in turn. One key refuses both sides, so the side is asked of the caller.
    /// </summary>
    internal static class ForeignKeyViolations
    {
        private const string MotorcycleOfRental = "FK_Rentals_Motorcycles_MotorcycleId";
        private const string DriverOfRental = "FK_Rentals_Drivers_DriverId";

        /// <summary>The exception for the violated key, or null when nobody decided what it means.</summary>
        public static DomainException? For(string? key, bool deleting) => (key, deleting) switch
        {
            (MotorcycleOfRental, true) => new BusinessRuleException("MOTORCYCLE_HAS_RENTALS", "Motorcycle cannot be deleted because it has rental records"),
            (MotorcycleOfRental, false) => new EntityNotFoundException("Motorcycle not found"),
            (DriverOfRental, false) => new EntityNotFoundException("Driver not found"),
            _ => null
        };
    }
}
