using Microsoft.Extensions.Configuration;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Infrastructure.Messaging;

namespace MotorcycleRental.Infrastructure.Payments
{
    /// <summary>Who is asked for the charges. Chosen by the setting "Payments:Provider".</summary>
    public enum PaymentProvider
    {
        /// <summary>Nobody: the charges wait.</summary>
        None,

        /// <summary>A provider that speaks the contract of ADR 0012 over HTTP.</summary>
        Http
    }

    public static class PaymentSetting
    {
        /// <summary>
        /// Reads the provider and the pace; an absent setting means the default, a wrong one stops the start. The message
        /// names the setting and never tells the secret.
        /// </summary>
        public static PaymentSettings Read(IConfiguration configuration)
        {
            var byDefault = new PaymentSettings();
            var asks = Provider(configuration) == PaymentProvider.Http;

            return new PaymentSettings
            {
                Url = asks ? Url(configuration) : null,
                Secret = asks ? Secret(configuration) : null,
                PollingInterval = Seconds(PaymentSettings.PollingIntervalKey, byDefault.PollingInterval),
                AttemptTimeout = Seconds(PaymentSettings.AttemptTimeoutKey, byDefault.AttemptTimeout),
                FirstRetryDelay = Seconds(PaymentSettings.FirstRetryDelayKey, byDefault.FirstRetryDelay),
                MaxRetryDelay = Seconds(PaymentSettings.MaxRetryDelayKey, byDefault.MaxRetryDelay),
                AskAgainAfter = Seconds(PaymentSettings.AskAgainAfterKey, byDefault.AskAgainAfter),
                BatchSize = OutboxSetting.AboveZero(configuration, PaymentSettings.BatchSizeKey, byDefault.BatchSize)
            };

            TimeSpan Seconds(string key, TimeSpan otherwise) =>
                TimeSpan.FromSeconds(OutboxSetting.AboveZero(configuration, key, otherwise.TotalSeconds));
        }

        private static PaymentProvider Provider(IConfiguration configuration)
        {
            var value = configuration[PaymentSettings.ProviderKey];
            if (string.IsNullOrWhiteSpace(value))
            {
                return PaymentProvider.None;
            }

            return Enum.TryParse<PaymentProvider>(value, ignoreCase: true, out var provider) && Enum.IsDefined(provider)
                ? provider
                : throw new InvalidOperationException(
                    $"The setting {PaymentSettings.ProviderKey} is '{value}'. Accepted values: {string.Join(", ", Enum.GetNames<PaymentProvider>())}.");
        }

        private static Uri Url(IConfiguration configuration) =>
            Uri.TryCreate(configuration[PaymentSettings.UrlKey], UriKind.Absolute, out var url) && url.Scheme is "http" or "https"
                ? url
                : throw new InvalidOperationException($"The setting {PaymentSettings.UrlKey} must be an absolute http or https address.");

        // It travels in a header, which carries only these characters
        private static string Secret(IConfiguration configuration) =>
            configuration[PaymentSettings.SecretKey] is { Length: > 0 } secret && secret.All(c => c is > ' ' and <= '~')
                ? secret
                : throw new InvalidOperationException($"The setting {PaymentSettings.SecretKey} is missing, or has a space or a character that a header cannot carry.");
    }
}
