using System.Text.Json;

namespace MotorcycleRental.Application.Payments
{
    /// <summary>What the provider says (ADR 0012). Only a confirmation has more than its kind.</summary>
    public sealed record PaymentEvent(string Type, Guid RentalId = default, long AmountInCents = 0, string Currency = "")
    {
        public const string Confirmed = "payment.confirmed";

        /// <summary>Null when it cannot be read. What a kind that is not known carries is not looked at.</summary>
        public static PaymentEvent? Read(byte[] body)
        {
            try
            {
                using var json = JsonDocument.Parse(body);
                if (json.RootElement.GetProperty("type").GetString() is not { } type) return null;
                if (type != Confirmed) return new PaymentEvent(type);

                var data = json.RootElement.GetProperty("data");
                return data.GetProperty("currency").GetString() is { } currency
                    ? new PaymentEvent(type, data.GetProperty("rentalId").GetGuid(), data.GetProperty("amountInCents").GetInt64(), currency)
                    : null;
            }
            catch (Exception unreadable) when (unreadable is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                // Not JSON, a field that is missing, of another type, or that does not hold the value
                return null;
            }
        }
    }
}
