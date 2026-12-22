namespace MotorcycleRental.Application.DTOs.Notification
{
    /// <summary>
    /// One stored notification. The identifier, model and plate are read from the event kept with it; they are
    /// null when what was kept cannot be read.
    /// </summary>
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
