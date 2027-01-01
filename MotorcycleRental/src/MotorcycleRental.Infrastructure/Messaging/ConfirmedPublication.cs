using MotorcycleRental.Application.Outbox;
using RabbitMQ.Client;

namespace MotorcycleRental.Infrastructure.Messaging
{
    /// <summary>
    /// Sends a message and returns only when the broker confirmed that it is in a queue. A message that was lost on the
    /// way, or that no queue receives, is an exception.
    /// </summary>
    internal static class ConfirmedPublication
    {
        private static readonly TimeSpan ConfirmationTimeout = TimeSpan.FromSeconds(10);

        public static void PublishConfirmed(
            this IConnection connection, string exchange, string routingKey, byte[] body, Action<IBasicProperties>? describe = null)
        {
            // A channel of its own for each message: a refusal of the broker closes the channel, not who publishes
            using var channel = connection.CreateModel();
            channel.ConfirmSelect();

            // The broker returns a message that no queue receives before it confirms it
            var returned = false;
            channel.BasicReturn += (_, _) => Volatile.Write(ref returned, true);

            var properties = channel.CreateBasicProperties();
            properties.Persistent = true;
            if (EventTrace.Current is { } trace)
            {
                properties.Headers = new Dictionary<string, object> { [EventTrace.Header] = trace };
            }
            describe?.Invoke(properties);

            channel.BasicPublish(exchange, routingKey, mandatory: true, basicProperties: properties, body: body);
            channel.WaitForConfirmsOrDie(ConfirmationTimeout);

            if (Volatile.Read(ref returned))
            {
                throw new InvalidOperationException($"No queue receives the routing key {routingKey} of the exchange {exchange}");
            }
        }
    }
}
