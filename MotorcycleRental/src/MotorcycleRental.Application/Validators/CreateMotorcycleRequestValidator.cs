using FluentValidation;
using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Domain.ValueObjects;

namespace MotorcycleRental.Application.Validators
{
    public class CreateMotorcycleRequestValidator : AbstractValidator<CreateMotorcycleRequest>
    {
        public CreateMotorcycleRequestValidator(TimeProvider clock)
        {
            var nextYear = clock.Today().Year + 1;

            // of a field that is missing, only that it is required
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.Identifier)
                .NotEmpty().WithMessage("Identifier is required")
                .MaximumLength(50).WithMessage("Identifier must not exceed 50 characters")
                .CanBeStored("Identifier");

            RuleFor(x => x.Year)
                .NotNull().WithMessage("Year is required")
                .InclusiveBetween(1900, nextYear)
                .WithMessage($"Year must be between 1900 and {nextYear}");

            RuleFor(x => x.Model)
                .NotEmpty().WithMessage("Model is required")
                .MaximumLength(100).WithMessage("Model must not exceed 100 characters")
                .CanBeStored("Model");

            RuleFor(x => x.Plate)
                .NotEmpty().WithMessage("Plate is required")
                .Must(Plate.HasValidFormat)
                .WithMessage("Plate must be in format ABC1234 or ABC1D23");
        }
    }
}
