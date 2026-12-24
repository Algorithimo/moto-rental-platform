using FluentValidation.Results;
using MotorcycleRental.Application.DTOs.Common;

namespace MotorcycleRental.Application.Validators
{
    public static class ValidationResultExtensions
    {
        /// <summary>The errors of a validator, each with the field it is about.</summary>
        public static IReadOnlyList<FieldError> FieldErrors(this ValidationResult result) =>
            [.. result.Errors.Select(e => new FieldError(e.PropertyName, e.ErrorMessage))];
    }
}
