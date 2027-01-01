using System.Collections.Concurrent;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Application.ExternalServices;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>Keeps what was published, in order. It stands in for the broker, or stands in front of the real publisher when given one.</summary>
internal sealed class RecordingPublisher(IMessagePublisher? real = null) : IMessagePublisher
{
    public ConcurrentQueue<IDomainEvent> Published { get; } = new();

    private int _loseTheNextConfirmation;

    /// <summary>The next message reaches the broker and who published is told that it did not.</summary>
    public void LoseTheNextConfirmation() => Volatile.Write(ref _loseTheNextConfirmation, 1);

    public async Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent
    {
        if (real is not null) await real.PublishAsync(message, routingKey);
        if (Interlocked.Exchange(ref _loseTheNextConfirmation, 0) == 1) throw new TimeoutException("The confirmation of the broker was lost");
        Published.Enqueue(message);
    }
}
