using System.Text.Json;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Application.Outbox
{
    /// <summary>How an event becomes a row of the outbox, and how the row becomes the same event again.</summary>
    public static class StoredEvents
    {
        public static OutboxMessage ToOutboxMessage(this MotorcycleCreatedEvent motorcycleCreated) =>
            new(motorcycleCreated.Id, nameof(MotorcycleCreatedEvent), JsonSerializer.Serialize(motorcycleCreated), motorcycleCreated.OccurredAt, EventTrace.Current);

        /// <summary>Publishes the event of the row with its own type, which the publisher writes in the message.</summary>
        public static Task PublishWithAsync(this OutboxMessage message, IMessagePublisher publisher) => message.Type switch
        {
            nameof(MotorcycleCreatedEvent) => publisher.PublishAsync(Read<MotorcycleCreatedEvent>(message)),
            _ => throw new NotSupportedException($"No event of type {message.Type} is known")
        };

        private static T Read<T>(OutboxMessage message) =>
            JsonSerializer.Deserialize<T>(message.Payload) ?? throw new InvalidOperationException($"The event {message.Id} has no content");
    }
}
