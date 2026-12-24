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
        public const string NotificationPerEvent = "UX_MotorcycleEvents_SourceEventId";

        private static readonly Dictionary<string, (string Code, string Message)> Refusals = new()
        {
            [ActiveRentalPerMotorcycle] = ("MOTORCYCLE_UNAVAILABLE", "Motorcycle is not available"),
            [ActiveRentalPerDriver] = ("DRIVER_HAS_ACTIVE_RENTAL", "Driver already has an active rental"),
            ["IX_Motorcycles_Plate"] = ("PLATE_EXISTS", "Plate already exists"),
            ["IX_Drivers_CNPJ"] = ("CNPJ_EXISTS", "CNPJ already exists"),
            ["IX_Drivers_CNH"] = ("CNH_EXISTS", "CNH already exists"),
            // No service checks the identifier before saving; the sentence is the one clients already receive (#132 decides the messages)
            ["IX_Drivers_Identifier"] = ("DRIVER_IDENTIFIER_EXISTS", "An error occurred while creating the driver"),
            [NotificationPerEvent] = ("EVENT_ALREADY_HANDLED", "Event already handled"),
        };

        public static bool TryGetRefusal(string? index, out (string Code, string Message) refusal) =>
            Refusals.TryGetValue(index ?? string.Empty, out refusal);
    }
}
