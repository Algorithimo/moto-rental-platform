namespace MotorcycleRental.Api.Clock
{
    /// <summary>The time zone whose day is the day of the business. Chosen by the setting "Business:TimeZone".</summary>
    public static class BusinessTimeZoneSetting
    {
        public const string Key = "Business:TimeZone";
        public const string Default = "America/Sao_Paulo";

        /// <summary>Reads the zone; an absent setting means the default, a name the system does not know stops the start.</summary>
        public static TimeZoneInfo Read(IConfiguration configuration)
        {
            var name = configuration[Key] ?? Default;

            return TimeZoneInfo.TryFindSystemTimeZoneById(name, out var zone)
                ? zone
                : throw new InvalidOperationException(
                    $"The setting {Key} is '{name}', which is not a time zone this system knows. Use an IANA name, for example {Default}.");
        }
    }
}
