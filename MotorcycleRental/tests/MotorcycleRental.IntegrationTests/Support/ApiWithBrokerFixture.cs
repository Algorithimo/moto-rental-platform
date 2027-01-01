using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Messaging;
using MotorcycleRental.Worker;
using Testcontainers.RabbitMq;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The API against PostgreSQL and RabbitMQ in containers, and the worker next to it with the real dispatcher,
/// publisher and consumer, as two processes would be.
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

    /// <summary>Makes the worker fail once between sending an event and marking it as sent.</summary>
    internal FirstMarkingFails FirstMarkingFails { get; } = new();

    /// <summary>Around the handler of the worker of the suite.</summary>
    internal HandlerProbe Probe { get; } = new();

    protected override async Task AfterStartAsync()
    {
        var builder = WorkerHost.CreateBuilder([], settings => settings.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = ConnectionString,
            ["Messaging:Provider"] = "RabbitMQ",
            ["RabbitMQ:HostName"] = _rabbit.Hostname,
            ["RabbitMQ:Port"] = _rabbit.GetMappedPublicPort(5672).ToString(CultureInfo.InvariantCulture),
            ["RabbitMQ:UserName"] = User,
            ["RabbitMQ:Password"] = Secret,
            // A pace for tests, which wait for what the worker sends
            ["Outbox:PollingIntervalSeconds"] = "0.1",
            ["Outbox:MaxRetryDelaySeconds"] = "1",
        }));
        builder.Services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(FirstMarkingFails));
        builder.Services.RemoveAll<IMessagePublisher>();
        builder.Services.AddSingleton<RabbitMQPublisher>();
        builder.Services.AddSingleton<IMessagePublisher>(services => new RecordingPublisher(services.GetRequiredService<RabbitMQPublisher>()));
        builder.Services.AddScoped<MotorcycleCreatedHandler>();
        builder.Services.AddScoped(services => Probe.Around(services.GetRequiredService<MotorcycleCreatedHandler>()));
        _worker = builder.Build();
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
        builder.UseSetting("RabbitMQ:Port", _rabbit.GetMappedPublicPort(5672).ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RabbitMQ:UserName", User);
        builder.UseSetting("RabbitMQ:Password", Secret);
    }

    /// <summary>
    /// What a test of this group does before it starts. A marker goes the whole way first: outbox and queue keep their
    /// order and the consumer handles one event at a time, so when the notification of the marker is stored, whatever
    /// an earlier test left behind was handled too, and the tables can be emptied.
    /// </summary>
    public async Task StartCleanAsync()
    {
        // Of the cutoff year, or no notification would tell that it arrived
        var marker = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-MARKER", 2024, "Model A", "MRK1A23");
        await OnDatabaseAsync(async db =>
        {
            db.OutboxMessages.Add(marker.ToOutboxMessage());
            await db.SaveChangesAsync();
        });
        // The clients of the broker connect again by themselves every five seconds
        await Eventually.TrueAsync(
            () => OnDatabaseAsync(async db =>
                await db.OutboxMessages.AnyAsync(m => m.Id == marker.Id && m.SentAt != null)
                && await db.MotorcycleEvents.AnyAsync(e => e.MotorcycleId == marker.MotorcycleId)),
            $"the marker of motorcycle {marker.MotorcycleId} sent and its notification stored", timeoutSeconds: 60);
        await ResetAsync();
    }

    /// <summary>A worker next to the one of the suite, with a virtual host made for one test.</summary>
    internal async Task<WorkerOfItsOwn> StartWorkerOfItsOwnAsync(params (string Key, string Value)[] settings)
    {
        var virtualHost = $"test-{Guid.NewGuid():N}";
        await BrokerControlAsync("add_vhost", virtualHost);
        await BrokerControlAsync("set_permissions", "-p", virtualHost, User, ".*", ".*", ".*");

        var worker = new WorkerOfItsOwn(ConnectionString, new RabbitMQOptions
        {
            HostName = _rabbit.Hostname,
            Port = _rabbit.GetMappedPublicPort(5672),
            UserName = User,
            Password = Secret,
            VirtualHost = virtualHost
        }, settings);
        await worker.StartAsync();
        return worker;
    }

    /// <summary>Publishes an event with the publisher of the worker, without passing through the outbox.</summary>
    public Task PublishAsync(MotorcycleCreatedEvent motorcycleCreated, string? routingKey = null) =>
        _worker!.Services.GetRequiredService<IMessagePublisher>().PublishAsync(motorcycleCreated, routingKey);

    /// <summary>The next event that the worker of the suite sends arrives, and its confirmation does not.</summary>
    public void LoseTheNextConfirmation() => ((RecordingPublisher)_worker!.Services.GetRequiredService<IMessagePublisher>()).LoseTheNextConfirmation();

    /// <summary>What the worker published since the suite started, in order.</summary>
    public IReadOnlyList<IDomainEvent> PublishedByTheWorker() =>
        [.. ((RecordingPublisher)_worker!.Services.GetRequiredService<IMessagePublisher>()).Published];

    /// <summary>
    /// Stops the broker and runs something while it is stopped. The container goes on, so the port is the same after;
    /// the command returns when the broker no longer listens, and at the end when it listens again.
    /// </summary>
    public async Task WithTheBrokerStoppedAsync(Func<Task> work)
    {
        await BrokerControlAsync("stop_app");
        try
        {
            await work();
        }
        finally
        {
            await BrokerControlAsync("start_app");
        }
    }

    private async Task BrokerControlAsync(params string[] command)
    {
        var result = await _rabbit.ExecAsync(["rabbitmqctl", .. command]);
        Assert.True(result.ExitCode == 0, $"rabbitmqctl {command[0]}: {result.Stdout} {result.Stderr}");
    }
}

[CollectionDefinition(Name)]
public sealed class ApiWithBrokerCollection : ICollectionFixture<ApiWithBrokerFixture>
{
    public const string Name = "API with a real database and a real broker";
}
