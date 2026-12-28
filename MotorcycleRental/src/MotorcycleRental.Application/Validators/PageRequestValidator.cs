using FluentValidation;
using MotorcycleRental.Application.DTOs.Common;

namespace MotorcycleRental.Application.Validators
{
    public class PageRequestValidator : AbstractValidator<PageRequest>
    {
        public PageRequestValidator()
        {
            RuleFor(x => x.Page)
                .GreaterThanOrEqualTo(PageRequest.FirstPage)
                .WithMessage($"Page must be at least {PageRequest.FirstPage}");

            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, PageRequest.MaxPageSize)
                .WithMessage($"Page size must be between 1 and {PageRequest.MaxPageSize}");
        }
    }
}
