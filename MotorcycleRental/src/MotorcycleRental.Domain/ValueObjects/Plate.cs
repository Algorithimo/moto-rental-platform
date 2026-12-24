using System.Text.RegularExpressions;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.Domain.ValueObjects
{
    public record Plate
    {
        public string Value { get; }

        public Plate(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new BusinessRuleException("PLATE_INVALID", "Plate cannot be empty");

            if (!HasValidFormat(value))
                throw new BusinessRuleException("PLATE_INVALID", "Plate format is invalid");

            Value = Normalized(value);
        }

        // Formato brasileiro: ABC1234 ou ABC1D23 (Mercosul)
        public static bool HasValidFormat(string value) =>
            Regex.IsMatch(Normalized(value), @"^[A-Z]{3}[0-9]{1}[A-Z0-9]{1}[0-9]{2}$");

        private static string Normalized(string value) => value.ToUpper().Trim();

        public override string ToString() => Value;
    }
}