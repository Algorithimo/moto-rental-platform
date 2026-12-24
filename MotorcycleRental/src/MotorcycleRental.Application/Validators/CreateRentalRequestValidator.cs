using FluentValidation;
using MotorcycleRental.Application.DTOs.Rental;

namespace MotorcycleRental.Application.Validators
{
    public class CreateRentalRequestValidator : AbstractValidator<CreateRentalRequest>
    {
        public CreateRentalRequestValidator()
        {
            // of a field that is missing, only that it is required
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.DriverId)
                .NotNull().WithMessage("Driver ID is required")
                .NotEqual(Guid.Empty).WithMessage("Driver ID cannot be all zeros");

            RuleFor(x => x.MotorcycleId)
                .NotNull().WithMessage("Motorcycle ID is required")
                .NotEqual(Guid.Empty).WithMessage("Motorcycle ID cannot be all zeros");

            RuleFor(x => x.Plan)
                .NotNull().WithMessage("Plan is required: Days7, Days15, Days30, Days45 or Days50")
                .IsInEnum().WithMessage("Invalid rental plan");
        }
    }
}