using System.Collections.Concurrent;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Application.ExternalServices;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>Stands in for the broker: keeps what the application asked to publish.</summary>
internal sealed class RecordingPublisher : IMessagePublisher
{
    public ConcurrentQueue<IDomainEvent> Published { get; } = new();

    public Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent
    {
        Published.Enqueue(message);
        return Task.CompletedTask;
    }
}
