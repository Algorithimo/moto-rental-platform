using FluentValidation;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Notification;
using MotorcycleRental.Application.Interfaces;
using MotorcycleRental.Application.Mappings;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Application.Services
{
    public class NotificationService : INotificationService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IValidator<ListNotificationsRequest> _listValidator;
        private readonly ILogger<NotificationService> _logger;

        public NotificationService(IUnitOfWork unitOfWork, IValidator<ListNotificationsRequest> listValidator, ILogger<NotificationService> logger)
        {
            _unitOfWork = unitOfWork;
            _listValidator = listValidator;
            _logger = logger;
        }

        public async Task<ApiResponse<NotificationListResponse>> ListAsync(ListNotificationsRequest request)
        {
            try
            {
                var validationResult = await _listValidator.ValidateAsync(request);
                if (!validationResult.IsValid)
                {
                    return ApiResponse<NotificationListResponse>.FailureResponse(
                        validationResult.Errors.Select(e => e.ErrorMessage).ToList()
                    );
                }

                var (items, total) = await _unitOfWork.MotorcycleEvents.GetPageNewestFirstAsync(request.Page, request.PageSize);

                var response = new NotificationListResponse(
                    items.Select(n => n.ToResponse()).ToList(),
                    request.Page,
                    request.PageSize,
                    total
                );

                return ApiResponse<NotificationListResponse>.SuccessResponse(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listing notifications");
                return ApiResponse<NotificationListResponse>.FailureResponse(
                    "An error occurred while retrieving the notifications");
            }
        }
    }
}