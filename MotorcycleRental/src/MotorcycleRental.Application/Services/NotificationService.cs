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
        private readonly IValidator<PageRequest> _listValidator;

        public NotificationService(IUnitOfWork unitOfWork, IValidator<PageRequest> listValidator)
        {
            _unitOfWork = unitOfWork;
            _listValidator = listValidator;
        }

        public async Task<ApiResponse<PagedResult<NotificationResponse>>> ListAsync(PageRequest request)
        {
            var validationResult = await _listValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return ApiResponse<PagedResult<NotificationResponse>>.ValidationFailure(
                    validationResult.FieldErrors()
                );
            }

            var (items, total) = await _unitOfWork.MotorcycleEvents.GetPageNewestFirstAsync(request.Page, request.PageSize);

            var response = new PagedResult<NotificationResponse>(
                items.Select(n => n.ToResponse()).ToList(),
                request.Page,
                request.PageSize,
                total
            );

            return ApiResponse<PagedResult<NotificationResponse>>.SuccessResponse(response);
        }
    }
}
