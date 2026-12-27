namespace MotorcycleRental.Application.DTOs.Notification
{
    /// <summary>A page of notifications, newest first, with the total of all stored.</summary>
    /// <param name="Items">The notifications of this page; empty when the page is after the last one.</param>
    /// <param name="Page">The number of this page; the first is 1.</param>
    /// <param name="PageSize">The number of notifications asked for in a page.</param>
    /// <param name="Total">How many notifications are stored, over every page.</param>
    public record NotificationListResponse(
        IEnumerable<NotificationResponse> Items,
        int Page,
        int PageSize,
        int Total
    );
}
