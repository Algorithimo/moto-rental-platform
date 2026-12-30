namespace MotorcycleRental.Application.Payments
{
    /// <summary>
    /// How the events of the provider are checked. The values come from the settings of the section "Payments:Webhook".
    /// It is not a record on purpose: a record writes every value in its text, and the key is one of them.
    /// </summary>
    public sealed class WebhookSettings
    {
        public const string SecretKey = "Payments:Webhook:Secret";
        public const string ToleranceKey = "Payments:Webhook:ToleranceSeconds";
        public const int DefaultToleranceSeconds = 300;

        /// <summary>The bytes of the secret, which the provider signs with.</summary>
        public required byte[] Key { get; init; }

        /// <summary>How far the time of an event may be from the clock of the platform, before it and after it.</summary>
        public int ToleranceSeconds { get; init; } = DefaultToleranceSeconds;
    }
}
