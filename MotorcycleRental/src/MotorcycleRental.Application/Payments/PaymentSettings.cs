namespace MotorcycleRental.Application.Payments
{
    /// <summary>
    /// How the provider is asked for the charges. The values come from the settings of the section "Payments".
    /// It is not a record on purpose: a record writes every value in its text, and the secret is one of them.
    /// </summary>
    public sealed class PaymentSettings
    {
        /// <summary>How long one request may take.</summary>
        public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(10);

        /// <summary>The wait after the first failure; it doubles at each failure after it.</summary>
        public TimeSpan FirstRetryDelay { get; init; } = TimeSpan.FromSeconds(5);

        /// <summary>The longest wait between two requests while they keep failing.</summary>
        public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(300);

        /// <summary>When an accepted charge is asked for again, if its confirmation did not come.</summary>
        public TimeSpan AskAgainAfter { get; init; } = TimeSpan.FromHours(1);

        /// <summary>How many charges are asked for at the same time.</summary>
        public int BatchSize { get; init; } = 10;
    }
}
