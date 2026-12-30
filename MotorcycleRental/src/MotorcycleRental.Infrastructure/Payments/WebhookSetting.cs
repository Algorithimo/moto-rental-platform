using System.Globalization;
using Microsoft.Extensions.Configuration;
using MotorcycleRental.Application.Payments;

namespace MotorcycleRental.Infrastructure.Payments
{
    public static class WebhookSetting
    {
        private const string Prefix = "whsec_";
        private const int LongestToleranceSeconds = 3600;

        /// <summary>
        /// Reads how the events are checked; null when there is no secret, and then no event is received. A wrong setting
        /// stops the start. The message names the setting and never tells the secret.
        /// </summary>
        public static WebhookSettings? Read(IConfiguration configuration)
        {
            var tolerance = Tolerance(configuration);
            var secret = configuration[WebhookSettings.SecretKey];
            return string.IsNullOrWhiteSpace(secret) ? null : new WebhookSettings { Key = Key(secret), ToleranceSeconds = tolerance };
        }

        // The form of Standard Webhooks: 24 to 64 bytes in base64, after the prefix
        private static byte[] Key(string secret)
        {
            var key = new byte[64];
            return secret.StartsWith(Prefix, StringComparison.Ordinal)
                && Convert.TryFromBase64String(secret[Prefix.Length..], key, out var length) && length >= 24
                ? key[..length]
                : throw new InvalidOperationException($"The setting {WebhookSettings.SecretKey} must be \"{Prefix}\" and 24 to 64 bytes in base64.");
        }

        private static int Tolerance(IConfiguration configuration)
        {
            var value = configuration[WebhookSettings.ToleranceKey];
            if (string.IsNullOrWhiteSpace(value)) return WebhookSettings.DefaultToleranceSeconds;

            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds is >= 1 and <= LongestToleranceSeconds
                ? seconds
                : throw new InvalidOperationException($"The setting {WebhookSettings.ToleranceKey} is '{value}'. It must be a whole number from 1 to {LongestToleranceSeconds}.");
        }
    }
}
