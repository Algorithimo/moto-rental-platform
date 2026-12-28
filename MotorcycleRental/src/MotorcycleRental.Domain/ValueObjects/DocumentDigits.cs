using System.Text.RegularExpressions;

namespace MotorcycleRental.Domain.ValueObjects
{
    /// <summary>The one cleaning of a company number or a licence number: only the digits from 0 to 9 are left.</summary>
    public static class DocumentDigits
    {
        // not \d: it keeps the digits of every script, and the same number in other digits would be another value
        public static string Of(string value) => Regex.Replace(value, "[^0-9]", "");
    }
}
