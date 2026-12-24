using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Application.ExternalServices
{
    public interface IMessagePublisher
    {
        Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent;
    }
}
