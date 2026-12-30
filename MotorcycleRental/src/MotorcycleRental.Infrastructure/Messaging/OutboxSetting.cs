using Microsoft.Extensions.Configuration;
using MotorcycleRental.Application.Outbox;

namespace MotorcycleRental.Infrastructure.Messaging
{
    public static class OutboxSetting
    {
        /// <summary>Reads the pace of the outbox; an absent setting means the default, one that is not above zero stops the start.</summary>
        public static OutboxSettings Read(IConfiguration configuration)
        {
            var byDefault = new OutboxSettings();

            return new OutboxSettings
            {
                PollingInterval = TimeSpan.FromSeconds(AboveZero(configuration, OutboxSettings.PollingIntervalKey, byDefault.PollingInterval.TotalSeconds)),
                BatchSize = AboveZero(configuration, OutboxSettings.BatchSizeKey, byDefault.BatchSize),
                MaxRetryDelay = TimeSpan.FromSeconds(AboveZero(configuration, OutboxSettings.MaxRetryDelayKey, byDefault.MaxRetryDelay.TotalSeconds)),
                RemoveSentAfter = TimeSpan.FromDays(AboveZero(configuration, OutboxSettings.RemoveSentAfterKey, byDefault.RemoveSentAfter.TotalDays))
            };
        }

        internal static T AboveZero<T>(IConfiguration configuration, string key, T byDefault) where T : struct, IComparable<T>
        {
            var value = configuration.GetValue(key, byDefault);

            return value.CompareTo(default) > 0
                ? value
                : throw new InvalidOperationException($"The setting {key} is '{value}'. It must be above zero.");
        }
    }
}
