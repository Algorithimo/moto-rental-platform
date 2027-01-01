using Microsoft.Extensions.Configuration;

namespace MotorcycleRental.Infrastructure.Telemetry
{
    public static class TelemetrySetting
    {
        public const string EndpointKey = "Telemetry:OtlpEndpoint";

        /// <summary>
        /// Where the traces and the metrics are sent, as OTLP over HTTP; null when the setting is absent, and then nothing is
        /// recorded. A wrong address stops the start.
        /// </summary>
        public static Uri? Read(IConfiguration configuration)
        {
            var value = configuration[EndpointKey];
            if (string.IsNullOrWhiteSpace(value)) return null;

            return Uri.TryCreate(value, UriKind.Absolute, out var address) && address.Scheme is "http" or "https"
                ? address
                : throw new InvalidOperationException($"The setting {EndpointKey} must be an absolute http or https address.");
        }
    }
}
