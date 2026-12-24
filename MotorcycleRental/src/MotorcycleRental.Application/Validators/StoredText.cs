using FluentValidation;

namespace MotorcycleRental.Application.Validators
{
    /// <summary>The null character is text for JSON and for a URL, and no text column holds it.</summary>
    public static class StoredText
    {
        public static bool CanHold(string? value) => value is null || !value.Contains('\0');

        public static string Refusal(string field) => $"{field} has a character that is not accepted: the null character (U+0000)";

        public static IRuleBuilderOptions<T, string> CanBeStored<T>(this IRuleBuilder<T, string> rule, string field) =>
            rule.Must(CanHold).WithMessage(Refusal(field));
    }
}
