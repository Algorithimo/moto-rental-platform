using Microsoft.Extensions.Primitives;

namespace MotorcycleRental.Api.Idempotency
{
    /// <summary>The header with which a client says that two requests are the same one.</summary>
    public static class IdempotencyKey
    {
        public const string Header = "Idempotency-Key";
        public const int MaxLength = 255;

        /// <summary>One value, not empty, with no control character, that fits in the column.</summary>
        public static bool IsValid(StringValues sent) =>
            sent is [{ Length: <= MaxLength } key] && !string.IsNullOrWhiteSpace(key) && !key.Any(char.IsControl);
    }
}
