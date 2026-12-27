namespace MotorcycleRental.Application.DTOs.Notification
{
    /// <summary>
    /// One stored notification. The identifier, model and plate are read from the event kept with it; they are
    /// null when what was kept cannot be read.
    /// </summary>
    /// <param name="Id">The id of the notification.</param>
    /// <param name="MotorcycleId">The id of the motorcycle that was registered.</param>
    /// <param name="Year">The year of the motorcycle.</param>
    /// <param name="StoredAt">When the notification was stored, in UTC.</param>
    /// <param name="Identifier">The code the client chose for the motorcycle, as it was registered.</param>
    /// <param name="Model">The model of the motorcycle, as it was registered.</param>
    /// <param name="Plate">The plate of the motorcycle, as it was registered.</param>
    public record NotificationResponse(
        Guid Id,
        Guid MotorcycleId,
        int Year,
        DateTime StoredAt,
        string? Identifier,
        string? Model,
        string? Plate
    );
}
