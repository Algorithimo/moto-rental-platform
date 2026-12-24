using FluentValidation;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Domain.ValueObjects;

namespace MotorcycleRental.Application.Validators
{
    public class UpdateMotorcyclePlateRequestValidator : AbstractValidator<UpdateMotorcyclePlateRequest>
    {
        public UpdateMotorcyclePlateRequestValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.Plate)
                .NotEmpty().WithMessage("Plate is required")
                .Must(Plate.HasValidFormat).WithMessage("Plate must be in format ABC1234 or ABC1D23");
        }
    }
}
