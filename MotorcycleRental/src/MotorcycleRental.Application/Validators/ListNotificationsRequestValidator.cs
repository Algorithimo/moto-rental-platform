using FluentValidation;
using MotorcycleRental.Application.DTOs.Notification;

namespace MotorcycleRental.Application.Validators
{
    public class ListNotificationsRequestValidator : AbstractValidator<ListNotificationsRequest>
    {
        public ListNotificationsRequestValidator()
        {
            RuleFor(x => x.Page)
                .GreaterThanOrEqualTo(ListNotificationsRequest.FirstPage)
                .WithMessage($"Page must be at least {ListNotificationsRequest.FirstPage}");

            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, ListNotificationsRequest.MaxPageSize)
                .WithMessage($"Page size must be between 1 and {ListNotificationsRequest.MaxPageSize}");
        }
    }
}
