using MotorcycleRental.Application.Common;

namespace MotorcycleRental.Application.Outbox
{
    /// <summary>The pace at which waiting events are sent. The values come from the settings of the section "Outbox".</summary>
    public sealed record OutboxSettings
    {
        public const string PollingIntervalKey = "Outbox:PollingIntervalSeconds";
        public const string BatchSizeKey = "Outbox:BatchSize";
        public const string MaxRetryDelayKey = "Outbox:MaxRetryDelaySeconds";

        /// <summary>How long to wait before looking for new events.</summary>
        public const string RemoveSentAfterKey = "Outbox:RemoveSentAfterDays";

        public TimeSpan PollingInterval { get; init; } = TimeSpan.FromSeconds(1);

        /// <summary>How many events are sent in one transaction, and so how many a crash can make repeat.</summary>
        public int BatchSize { get; init; } = 20;

        /// <summary>The longest wait between two attempts while sending keeps failing.</summary>
        public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(60);

        /// <summary>The wait after this many failures in a row: the interval, doubled at each failure after the first.</summary>
        /// <summary>How long after it was sent an event is removed.</summary>
        public TimeSpan RemoveSentAfter { get; init; } = TimeSpan.FromDays(7);

        public TimeSpan WaitAfter(int failures) =>
            failures == 0 ? PollingInterval : GrowingWait.After(failures, PollingInterval, MaxRetryDelay);
    }
}
