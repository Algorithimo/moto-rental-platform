using Microsoft.Extensions.Configuration;

namespace MotorcycleRental.Infrastructure.Messaging
{
    /// <summary>Where the events of the application go. Chosen by the setting "Messaging:Provider".</summary>
    public enum MessagingProvider
    {
        /// <summary>No broker: events wait in the outbox, and the worker does not start.</summary>
        None,
        RabbitMQ
    }

    public static class MessagingProviderSetting
    {
        public const string Key = "Messaging:Provider";

        /// <summary>Reads the provider; an absent setting means none, an unknown value stops the start.</summary>
        public static MessagingProvider Read(IConfiguration configuration)
        {
            var value = configuration[Key];

            if (string.IsNullOrWhiteSpace(value))
            {
                return MessagingProvider.None;
            }

            if (Enum.TryParse<MessagingProvider>(value, ignoreCase: true, out var provider) && Enum.IsDefined(provider))
            {
                return provider;
            }

            throw new InvalidOperationException(
                $"The setting {Key} is '{value}'. Accepted values: {string.Join(", ", Enum.GetNames<MessagingProvider>())}.");
        }
    }
}
