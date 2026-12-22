using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Notification;

namespace MotorcycleRental.Application.Interfaces
{
    public interface INotificationService
    {
        Task<ApiResponse<NotificationListResponse>> ListAsync(ListNotificationsRequest request);
    }
}
