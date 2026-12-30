using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MotorcycleRental.Application.Payments
{
    public enum WebhookCheck
    {
        Good,
        WrongSignature,
        WrongTime
    }

    /// <summary>
    /// Says whether an event comes from who has the secret, and was sent now (ADR 0012): HMAC-SHA256 of "id.timestamp.body",
    /// in the form of Standard Webhooks. Nothing of the event is believed before.
    /// </summary>
    public class WebhookVerifier(WebhookSettings settings, TimeProvider clock)
    {
        /// <summary>The headers as they were received, empty when missing, and the bytes of the body.</summary>
        public WebhookCheck Check(string id, string timestamp, string signatures, byte[] body)
        {
            // A full stop separates the signed parts, so an id with one could be read in two ways
            if (id.Length == 0 || id.Contains('.')) return WebhookCheck.WrongSignature;

            byte[] signed = [.. Encoding.UTF8.GetBytes($"{id}.{timestamp}."), .. body];
            var expected = Encoding.UTF8.GetBytes("v1," + Convert.ToBase64String(HMACSHA256.HashData(settings.Key, signed)));
            if (!signatures.Split(' ').Any(one => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(one), expected)))
            {
                return WebhookCheck.WrongSignature;
            }

            // Compared as numbers: a date could not hold every one of them
            return long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
                && Math.Abs(clock.GetUtcNow().ToUnixTimeSeconds() - seconds) <= settings.ToleranceSeconds
                ? WebhookCheck.Good
                : WebhookCheck.WrongTime;
        }
    }
}
