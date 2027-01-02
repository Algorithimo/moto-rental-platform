using Microsoft.Extensions.Configuration;
using MotorcycleRental.Application.LiveUpdates;
using MotorcycleRental.Infrastructure.Messaging;

namespace MotorcycleRental.Infrastructure.LiveUpdates
{
    public static class LiveUpdatesSetting
    {
        /// <summary>Reads the pace of the live channel; an absent setting means the default, a wrong one stops the start.</summary>
        public static LiveUpdatesSettings Read(IConfiguration configuration)
        {
            var byDefault = new LiveUpdatesSettings();
            var settings = new LiveUpdatesSettings
            {
                Enabled = configuration.GetValue(LiveUpdatesSettings.EnabledKey, byDefault.Enabled),
                PollingInterval = Seconds(LiveUpdatesSettings.PollingIntervalKey, byDefault.PollingInterval),
                RoundTimeout = Seconds(LiveUpdatesSettings.RoundTimeoutKey, byDefault.RoundTimeout),
                LookBack = Seconds(LiveUpdatesSettings.LookBackKey, byDefault.LookBack),
                RemoveAfter = TimeSpan.FromMinutes(OutboxSetting.AboveZero(configuration, LiveUpdatesSettings.RemoveAfterKey, byDefault.RemoveAfter.TotalMinutes))
            };

            return settings.RemoveAfter > settings.LookBack
                ? settings
                : throw new InvalidOperationException(
                    $"The setting {LiveUpdatesSettings.RemoveAfterKey} must be longer than {LiveUpdatesSettings.LookBackKey}, or a change would be removed before it is told.");

            TimeSpan Seconds(string key, TimeSpan otherwise) =>
                TimeSpan.FromSeconds(OutboxSetting.AboveZero(configuration, key, otherwise.TotalSeconds));
        }
    }
}
