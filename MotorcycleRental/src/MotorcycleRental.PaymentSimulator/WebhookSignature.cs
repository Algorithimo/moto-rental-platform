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

        /// <summary>Reads the secret: the prefix and then the key in base64.</summary>
        public static WebhookSignature From(string secret) => new(Convert.FromBase64String(secret[Prefix.Length..]));

        /// <summary>The value of the header "webhook-signature", over the bytes that are sent.</summary>
        public string Sign(string id, long timestamp, byte[] body)
        {
            byte[] signed = [.. Encoding.UTF8.GetBytes($"{id}.{timestamp}."), .. body];
            return "v1," + Convert.ToBase64String(HMACSHA256.HashData(key, signed));
        }
    }
}
