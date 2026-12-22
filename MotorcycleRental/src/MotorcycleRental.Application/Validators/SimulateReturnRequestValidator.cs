using FluentValidation;
using MotorcycleRental.Application.DTOs.Rental;

namespace MotorcycleRental.Application.Validators
{
    public class SimulateReturnRequestValidator : AbstractValidator<SimulateReturnRequest>
    {
        public SimulateReturnRequestValidator()
        {
            RuleFor(x => x.ReturnDate)
                .NotNull().WithMessage("Return date is required");
        }
    }
}
