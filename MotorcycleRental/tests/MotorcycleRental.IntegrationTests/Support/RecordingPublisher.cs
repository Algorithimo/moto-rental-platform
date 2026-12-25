using System.Collections.Concurrent;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Application.ExternalServices;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>Keeps what was published, in order. It stands in for the broker, or stands in front of the real publisher when given one.</summary>
internal sealed class RecordingPublisher(IMessagePublisher? real = null) : IMessagePublisher
{
    public ConcurrentQueue<IDomainEvent> Published { get; } = new();

    public async Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent
    {
        if (real is not null) await real.PublishAsync(message, routingKey);
        Published.Enqueue(message);
    }
}
