using FluentValidation;
using MotorcycleRental.Application.DTOs.Rental;

namespace MotorcycleRental.Application.Validators
{
    public class CreateRentalRequestValidator : AbstractValidator<CreateRentalRequest>
    {
        public CreateRentalRequestValidator()
        {
            RuleFor(x => x.DriverId)
                .NotEmpty().WithMessage("Driver ID is required");

            RuleFor(x => x.MotorcycleId)
                .NotEmpty().WithMessage("Motorcycle ID is required");

            RuleFor(x => x.Plan)
                .IsInEnum().WithMessage("Invalid rental plan");
        }
    }
}