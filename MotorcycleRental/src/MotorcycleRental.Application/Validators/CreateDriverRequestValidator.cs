using FluentValidation;
using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.ValueObjects;

namespace MotorcycleRental.Application.Validators
{
    public class CreateDriverRequestValidator : AbstractValidator<CreateDriverRequest>
    {
        private readonly TimeProvider _clock;

        public CreateDriverRequestValidator(TimeProvider clock)
        {
            _clock = clock;
            // of a field that is missing, only that it is required
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.Identifier)
                .NotEmpty().WithMessage("Identifier is required")
                .MaximumLength(50).WithMessage("Identifier must not exceed 50 characters")
                .CanBeStored("Identifier");

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Name is required")
                .MinimumLength(3).WithMessage("Name must have at least 3 characters")
                .MaximumLength(200).WithMessage("Name must not exceed 200 characters")
                .CanBeStored("Name");

            RuleFor(x => x.CNPJ)
                .NotEmpty().WithMessage("CNPJ is required")
                .Must(BeValidCNPJFormat).WithMessage("CNPJ must have 14 digits")
                .Must(cnpj => CNPJ.IsValid(Digits(cnpj))).WithMessage("CNPJ is not valid");

            RuleFor(x => x.BirthDate)
                .NotEmpty().WithMessage("Birth date is required")
                .Must(BeAtLeast18YearsOld).WithMessage("Driver must be at least 18 years old")
                .Must(birthDate => birthDate >= _clock.Today().AddYears(-100)).WithMessage("Birth date cannot be more than 100 years ago");

            RuleFor(x => x.CNHNumber)
                .NotEmpty().WithMessage("CNH number is required")
                .Must(BeValidCNHFormat).WithMessage("CNH must have 11 digits");

            // A request without the category must not become category A, the first value of the enumeration.
            RuleFor(x => x.CNHType)
                .NotNull().WithMessage("CNH type is required: A, B or AB")
                .IsInEnum().WithMessage("Invalid CNH type");
        }

        private bool BeValidCNPJFormat(string cnpj)
        {
            if (string.IsNullOrWhiteSpace(cnpj))
                return false;

            return Digits(cnpj).Length == 14;
        }

        private bool BeValidCNHFormat(string cnh)
        {
            if (string.IsNullOrWhiteSpace(cnh))
                return false;

            return Digits(cnh).Length == 11;
        }

        private static string Digits(string value) => System.Text.RegularExpressions.Regex.Replace(value, @"[^\d]", "");

        private bool BeAtLeast18YearsOld(DateTime? sent)
        {
            var birthDate = sent!.Value;
            var today = _clock.Today();
            var age = today.Year - birthDate.Year;
            if (birthDate.Date > today.AddYears(-age)) age--;
            return age >= 18;
        }
    }
}