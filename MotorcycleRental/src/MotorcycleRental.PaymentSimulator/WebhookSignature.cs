using System.Security.Cryptography;
using System.Text;

namespace MotorcycleRental.PaymentSimulator
{
    /// <summary>
    /// Signs an event in the form of Standard Webhooks (docs/adr/0012-payment-events-and-live-updates.md):
    /// HMAC-SHA256 of "id.timestamp.body".
    /// </summary>
    public sealed class WebhookSignature(byte[] key)
    {
        private const string Prefix = "whsec_";

        /// <summary>Reads the secret, "whsec_" and then 24 to 64 bytes in base64; null when it is something else.</summary>
        public static WebhookSignature? From(string secret)
        {
            var key = new byte[64];
            return secret.StartsWith(Prefix, StringComparison.Ordinal)
                && Convert.TryFromBase64String(secret[Prefix.Length..], key, out var length) && length >= 24
                ? new WebhookSignature(key[..length])
                : null;
        }

        /// <summary>The value of the header "webhook-signature", over the bytes that are sent.</summary>
        public string Sign(string id, long timestamp, byte[] body)
        {
            byte[] signed = [.. Encoding.UTF8.GetBytes($"{id}.{timestamp}."), .. body];
            return "v1," + Convert.ToBase64String(HMACSHA256.HashData(key, signed));
        }
    }
}
