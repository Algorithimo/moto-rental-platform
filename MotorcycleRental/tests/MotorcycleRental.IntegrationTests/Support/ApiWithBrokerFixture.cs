using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MotorcycleRental.Infrastructure.Messaging;
using MotorcycleRental.Worker;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Testcontainers.RabbitMq;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The API against PostgreSQL and RabbitMQ in containers, with its real publisher, and the worker next to it
/// with the real consumer, as two processes would be.
/// </summary>
public sealed class ApiWithBrokerFixture : ApiFixture
{
    // A container that lives for one test run: its secret is made up at each run.
    private const string User = "suite";
    private static readonly string Secret = Guid.NewGuid().ToString("N");

    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:3-management-alpine")
        .WithUsername(User).WithPassword(Secret).Build();

    protected override Task StartBrokerAsync() => _rabbit.StartAsync();

    private IHost? _worker;

    protected override async Task AfterStartAsync()
    {
        _worker = WorkerHost.CreateBuilder([], settings => settings.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = ConnectionString,
            ["Messaging:Provider"] = "RabbitMQ",
            ["RabbitMQ:HostName"] = _rabbit.Hostname,
            ["RabbitMQ:Port"] = _rabbit.GetMappedPublicPort(5672).ToString(),
            ["RabbitMQ:UserName"] = User,
            ["RabbitMQ:Password"] = Secret,
        })).Build();
        await _worker.StartAsync();
    }

    protected override async ValueTask StopBrokerAsync()
    {
        if (_worker is not null)
        {
            await _worker.StopAsync();
            _worker.Dispose();
        }
        await _rabbit.DisposeAsync();
    }

    protected override void ConfigureBroker(IWebHostBuilder builder)
    {
        builder.UseSetting("Messaging:Provider", "RabbitMQ");
        builder.UseSetting("RabbitMQ:HostName", _rabbit.Hostname);
        builder.UseSetting("RabbitMQ:Port", _rabbit.GetMappedPublicPort(5672).ToString());
        builder.UseSetting("RabbitMQ:UserName", User);
        builder.UseSetting("RabbitMQ:Password", Secret);
    }

    /// <summary>Publishes an event with the publisher of the API, as the registration of a motorcycle does.</summary>
    public Task PublishAsync(MotorcycleRental.Domain.Events.MotorcycleCreatedEvent motorcycleCreated, string? routingKey = null) =>
        Services.GetRequiredService<MotorcycleRental.Application.ExternalServices.IMessagePublisher>().PublishAsync(motorcycleCreated, routingKey);

    /// <summary>
    /// Polls the broker until the queue of the consumer exists and one consumer listens to it. A message published
    /// before that would be dropped by the exchange.
    /// </summary>
    public Task ConsumerIsListeningAsync()
    {
        var options = Services.GetRequiredService<IOptions<RabbitMQOptions>>().Value;
        var factory = new ConnectionFactory { Uri = new Uri(_rabbit.GetConnectionString()) };

        return Eventually.TrueAsync(() =>
        {
            try
            {
                using var connection = factory.CreateConnection();
                using var channel = connection.CreateModel();
                return Task.FromResult(channel.QueueDeclarePassive(options.QueueName).ConsumerCount == 1);
            }
            catch (OperationInterruptedException)
            {
                return Task.FromResult(false); // the queue does not exist yet
            }
        }, $"one consumer on the queue {options.QueueName}");
    }
}

[CollectionDefinition(Name)]
public sealed class ApiWithBrokerCollection : ICollectionFixture<ApiWithBrokerFixture>
{
    public const string Name = "API with a real database and a real broker";
}
