namespace MotorcycleRental.Application.DTOs.Notification
{
    /// <summary>The page of stored notifications that an administrator asks for. Pages start at 1.</summary>
    public record ListNotificationsRequest(int Page = ListNotificationsRequest.FirstPage, int PageSize = ListNotificationsRequest.DefaultPageSize)
    {
        public const int FirstPage = 1;
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;
    }
}
