using FluentValidation;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Notification;
using MotorcycleRental.Application.Interfaces;
using MotorcycleRental.Application.Mappings;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Application.Services
{
    public class NotificationService : INotificationService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IValidator<ListNotificationsRequest> _listValidator;

        public NotificationService(IUnitOfWork unitOfWork, IValidator<ListNotificationsRequest> listValidator)
        {
            _unitOfWork = unitOfWork;
            _listValidator = listValidator;
        }

        public async Task<ApiResponse<NotificationListResponse>> ListAsync(ListNotificationsRequest request)
        {
            var validationResult = await _listValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return ApiResponse<NotificationListResponse>.ValidationFailure(
                    validationResult.FieldErrors()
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
    }
}