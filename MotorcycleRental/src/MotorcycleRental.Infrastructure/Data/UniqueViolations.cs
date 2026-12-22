namespace MotorcycleRental.Infrastructure.Data
{
    /// <summary>
    /// What a client is told when the database refuses a row because of a unique index. The index is the guard
    /// against two requests at the same moment; the message is the one the service gives when they come in turn.
    /// </summary>
    internal static class UniqueViolations
    {
        public const string ActiveRentalPerMotorcycle = "UX_Rentals_ActiveMotorcycle";
        public const string ActiveRentalPerDriver = "UX_Rentals_ActiveDriver";

        private static readonly Dictionary<string, (string Code, string Message)> Refusals = new()
        {
            [ActiveRentalPerMotorcycle] = ("MOTORCYCLE_UNAVAILABLE", "Motorcycle is not available"),
            [ActiveRentalPerDriver] = ("DRIVER_HAS_ACTIVE_RENTAL", "Driver already has an active rental"),
        };

        public static bool TryGetRefusal(string? index, out (string Code, string Message) refusal) =>
            Refusals.TryGetValue(index ?? string.Empty, out refusal);
    }
}
