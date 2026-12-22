namespace MotorcycleRental.Application.DTOs.Notification
{
    /// <summary>A page of notifications, newest first, with the total of all stored.</summary>
    public record NotificationListResponse(
        IEnumerable<NotificationResponse> Items,
        int Page,
        int PageSize,
        int Total
    );
}
