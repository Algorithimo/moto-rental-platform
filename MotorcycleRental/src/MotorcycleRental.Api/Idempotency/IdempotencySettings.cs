namespace MotorcycleRental.Api.Idempotency
{
    /// <summary>For how long an answer is kept, and how long a request may hold a key without answering.</summary>
    public sealed record IdempotencySettings(TimeSpan KeyLifetime, TimeSpan ClaimTime, TimeSpan RemoveAfter)
    {
        public const string KeyLifetimeKey = "Idempotency:KeyLifetimeHours";
        public const string ClaimTimeKey = "Idempotency:ClaimSeconds";

        /// <summary>Reads the settings; an absent one means the default, one that is not above zero stops the start.</summary>
        /// <summary>How long after it expired a key is removed.</summary>
        public const string RemoveAfterKey = "Idempotency:RemoveAfterHours";

        public static IdempotencySettings Read(IConfiguration configuration) => new(
            TimeSpan.FromHours(AboveZero(configuration, KeyLifetimeKey, 24)),
            TimeSpan.FromSeconds(AboveZero(configuration, ClaimTimeKey, 60)),
            TimeSpan.FromHours(AboveZero(configuration, RemoveAfterKey, 24)));

        private static double AboveZero(IConfiguration configuration, string key, double byDefault)
        {
            var value = configuration.GetValue(key, byDefault);

            return value > 0
                ? value
                : throw new InvalidOperationException($"The setting {key} is '{value}'. It must be above zero.");
        }
    }
}
