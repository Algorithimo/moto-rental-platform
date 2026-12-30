using System.Globalization;

namespace MotorcycleRental.PaymentSimulator
{
    /// <summary>What the simulator is told when it starts. A wrong setting stops the start, and its value is never told: it may be a secret.</summary>
    public sealed record SimulatorSettings(
        string ChargesUrl,
        string ControlsUrl,
        string ChargesSecret,
        string ControlsSecret,
        Uri WebhookUrl,
        WebhookSignature Signature,
        TimeSpan ConfirmAfter,
        TimeSpan Timeout,
        TimeSpan FirstRetry,
        int Attempts)
    {
        /// <summary>No wait is longer than this, whoever asks for it: the event would stay on its way, and a new request for its charge would send nothing.</summary>
        public static readonly TimeSpan LongestWait = TimeSpan.FromHours(1);

        public static SimulatorSettings Read(IConfiguration configuration)
        {
            const string webhookUrl = "Webhook:Url", webhookSecret = "Webhook:Secret", attempts = "Webhook:Attempts";
            string[] secrets = [webhookSecret, "Charges:Secret", "Controls:Secret"];

            foreach (var repeated in secrets.GroupBy(name => Text(configuration, name)).Where(group => group.Count() > 1))
                throw Wrong(string.Join(" and ", repeated), "must not have the same value");

            if (!Uri.TryCreate(Text(configuration, webhookUrl), UriKind.Absolute, out var address) || address.Scheme is not ("http" or "https"))
                throw Wrong(webhookUrl, "must be an absolute http or https address");

            if (!int.TryParse(configuration[attempts] ?? "8", NumberStyles.None, CultureInfo.InvariantCulture, out var limit) || limit < 1)
                throw Wrong(attempts, "must be a whole number from 1");

            return new SimulatorSettings(
                configuration["Charges:Url"] ?? "http://+:8080",
                configuration["Controls:Url"] ?? "http://+:8081",
                Text(configuration, "Charges:Secret"),
                Text(configuration, "Controls:Secret"),
                address,
                WebhookSignature.From(Text(configuration, webhookSecret))
                    ?? throw Wrong(webhookSecret, "must be \"whsec_\" and 24 to 64 bytes in base64"),
                Seconds(configuration, "Webhook:ConfirmAfterSeconds", "2", zeroIsGood: true),
                Seconds(configuration, "Webhook:TimeoutSeconds", "10"),
                Seconds(configuration, "Webhook:FirstRetrySeconds", "5"),
                limit);
        }

        private static string Text(IConfiguration configuration, string name) =>
            configuration[name] is { } value && !string.IsNullOrWhiteSpace(value) ? value : throw Wrong(name, "is missing");

        private static TimeSpan Seconds(IConfiguration configuration, string name, string byDefault, bool zeroIsGood = false) =>
            double.TryParse(configuration[name] ?? byDefault, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            && (seconds > 0 || (zeroIsGood && seconds == 0)) && seconds <= LongestWait.TotalSeconds
                ? TimeSpan.FromSeconds(seconds)
                : throw Wrong(name, $"must be a number of seconds {(zeroIsGood ? "from" : "above")} 0, up to one hour");

        private static InvalidOperationException Wrong(string name, string why) => new($"The setting {name} {why}.");
    }
}
