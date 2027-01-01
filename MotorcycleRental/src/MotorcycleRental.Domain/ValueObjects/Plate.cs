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

#pragma warning disable CA1304, CA1311 // a culture here would change which plates are accepted
        public static string Normalized(string value) => value.ToUpper().Trim();
#pragma warning restore CA1304, CA1311

        public override string ToString() => Value;
    }
}
