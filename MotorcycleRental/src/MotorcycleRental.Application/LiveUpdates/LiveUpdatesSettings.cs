namespace MotorcycleRental.Application.LiveUpdates
{
    /// <summary>The pace of the live channel. The values come from the settings of the section "LiveUpdates".</summary>
    public sealed class LiveUpdatesSettings
    {
        public const string EnabledKey = "LiveUpdates:Enabled";
        public const string PollingIntervalKey = "LiveUpdates:PollingIntervalSeconds";
        public const string RoundTimeoutKey = "LiveUpdates:RoundTimeoutSeconds";
        public const string LookBackKey = "LiveUpdates:LookBackSeconds";
        public const string RemoveAfterKey = "LiveUpdates:RemoveAfterMinutes";

        /// <summary>Off, the addresses do not exist and nobody reads the changes, which go on being stored.</summary>
        public bool Enabled { get; init; } = true;

        /// <summary>How long to wait between two rounds.</summary>
        public TimeSpan PollingInterval { get; init; } = TimeSpan.FromSeconds(1);

        /// <summary>How long the reading of a round may take, and the removal too.</summary>
        public TimeSpan RoundTimeout { get; init; } = TimeSpan.FromSeconds(5);

        /// <summary>How far before the last reading each one starts, for the changes that were committed late.</summary>
        public TimeSpan LookBack { get; init; } = TimeSpan.FromSeconds(60);

        /// <summary>How old a change is removed.</summary>
        public TimeSpan RemoveAfter { get; init; } = TimeSpan.FromMinutes(60);
    }
}
