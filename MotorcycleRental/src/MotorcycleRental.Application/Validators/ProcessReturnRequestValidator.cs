using FluentValidation;
using MotorcycleRental.Application.DTOs.Rental;

namespace MotorcycleRental.Application.Validators
{
    public class ProcessReturnRequestValidator : AbstractValidator<ProcessReturnRequest>
    {
        public ProcessReturnRequestValidator()
        {
            RuleFor(x => x.ReturnDate)
                .NotNull().WithMessage("Return date is required");
        }
    }
}
