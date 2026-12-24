using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Infrastructure.Messaging;
using RabbitMQ.Client.Exceptions;

namespace MotorcycleRental.UnitTests.Infrastructure;

public class RabbitMQPublisherTests
{
    [Fact]
    public async Task An_unreachable_broker_is_a_failed_publication_and_not_a_failure_to_build_the_publisher()
    {
        // A port where nothing listens
        var nowhere = Options.Create(new RabbitMQOptions { HostName = "127.0.0.1", Port = 1 });

        using var publisher = new RabbitMQPublisher(nowhere, NullLogger<RabbitMQPublisher>.Instance);

        await Assert.ThrowsAsync<BrokerUnreachableException>(() =>
            publisher.PublishAsync(new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-001", 2024, "Model A", "ABC1D23")));
    }
}
