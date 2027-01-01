using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Infrastructure.Messaging;
using MotorcycleRental.Worker;
using Npgsql;
using OpenTelemetry.Trace;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// A worker that consumes and does not send, with the queues of a virtual host made for one test and a door between it
/// and the database. The worker of the suite does not see these events. It asks for the charges when the settings of
/// the test name a provider.
/// </summary>
internal sealed class WorkerOfItsOwn : IAsyncDisposable
{
    private const string DeadLetterQueue = "motorcycle.failed.dlq";

    private readonly RabbitMQOptions _broker;
    private readonly string _connectionString;
    private readonly (string Key, string Value)[] _settings;
    private IHost? _host;

    public WorkerOfItsOwn(string connectionString, RabbitMQOptions broker, (string Key, string Value)[] settings)
    {
        _broker = broker;
        _settings = settings;
        var database = new NpgsqlConnectionStringBuilder(connectionString);
        Door = new DatabaseDoor(database.Host!, database.Port);
        // Short limits, so that a database that never answers is noticed soon
        (database.Host, database.Port, database.Timeout, database.CommandTimeout) = ("127.0.0.1", Door.Port, 1, 1);
        _connectionString = database.ConnectionString;
    }

    public DatabaseDoor Door { get; }

    public HandlerProbe Probe { get; } = new();

    public RecordingLogger Log { get; } = new();

    /// <summary>What the rest of the worker writes.</summary>
    public RecordedLog EveryLog { get; } = new();

    /// <summary>What the worker tells of its work, when the settings of the test name an address for it.</summary>
    public KeptSpans Spans { get; } = new();

    public async Task StartAsync()
    {
        var builder = WorkerHost.CreateBuilder([], settings => settings.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = _connectionString,
            ["Messaging:Provider"] = "RabbitMQ",
        }).AddInMemoryCollection(_settings.ToDictionary(s => s.Key, s => (string?)s.Value)));
        builder.Services.AddSingleton<ILoggerFactory>(EveryLog);
        builder.Services.AddSingleton(Options.Create(_broker));
        builder.Services.AddSingleton<ILogger<MotorcycleEventConsumer>>(Log);
        builder.Services.AddScoped<MotorcycleCreatedHandler>();
        builder.Services.AddScoped(services => Probe.Around(services.GetRequiredService<MotorcycleCreatedHandler>()));
        builder.Services.ConfigureOpenTelemetryTracerProvider(traces => traces.AddProcessor(Spans));
        // It would send the events of the API to this virtual host
        builder.Services.Remove(builder.Services.Single(s => s.ImplementationType == typeof(OutboxDispatcherService)));

        _host = builder.Build();
        await _host.StartAsync();
        await Eventually.TrueAsync(() => Task.FromResult(Consumers() == 1), "one consumer on the queue of the test");
    }

    public Task PublishAsync(MotorcycleCreatedEvent motorcycleCreated)
    {
        using var publisher = new RabbitMQPublisher(Options.Create(_broker), NullLogger<RabbitMQPublisher>.Instance);
        return publisher.PublishAsync(motorcycleCreated);
    }

    /// <summary>Publishes a body that the publisher of the application would never write, or with a trace that it would not.</summary>
    public void PublishText(string body, object? trace = null) => OnBroker(channel =>
    {
        channel.ConfirmSelect();
        var properties = channel.CreateBasicProperties();
        if (trace is not null) properties.Headers = new Dictionary<string, object> { [EventTrace.Header] = trace };
        channel.BasicPublish(_broker.ExchangeName, _broker.RoutingKey, properties, Encoding.UTF8.GetBytes(body));
        channel.WaitForConfirmsOrDie();
        return true;
    });

    /// <summary>How many events wait in the queue, without the ones a consumer holds.</summary>
    public int Ready() => (int)OnBroker(channel => channel.QueueDeclarePassive(_broker.QueueName).MessageCount);

    public int DeadLetters() => (int)OnBroker(channel => channel.QueueDeclarePassive(DeadLetterQueue).MessageCount);

    /// <summary>Takes the one message of the dead-letter queue: the body it had, and how many times it was tried.</summary>
    public (string? Body, int Attempts) OnlyDeadLetter() => OnlyDeadLetter(out _);

    /// <summary>The same, with the trace that the message carries.</summary>
    public (string? Body, int Attempts) OnlyDeadLetter(out string? trace)
    {
        (var letter, trace) = OnBroker(channel =>
        {
            var message = channel.BasicGet(DeadLetterQueue, autoAck: true);
            Assert.NotNull(message);
            Assert.Equal(0u, message.MessageCount);
            using var content = JsonDocument.Parse(message.Body);
            object? header = null;
            message.BasicProperties.Headers?.TryGetValue(EventTrace.Header, out header);
            return ((content.RootElement.GetProperty("OriginalMessage").GetString(), content.RootElement.GetProperty("Attempts").GetInt32()),
                header is byte[] text ? Encoding.UTF8.GetString(text) : null);
        });
        return letter;
    }

    public void RemoveTheDeadLetterQueue() => OnBroker(channel => channel.QueueDelete(DeadLetterQueue));

    public void RestoreTheDeadLetterQueue() => OnBroker(channel =>
    {
        channel.QueueDeclare(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        channel.QueueBind(DeadLetterQueue, _broker.ExchangeName, "motorcycle.failed");
        return true;
    });

    public int Consumers()
    {
        try
        {
            return (int)OnBroker(channel => channel.QueueDeclarePassive(_broker.QueueName).ConsumerCount);
        }
        catch (OperationInterruptedException)
        {
            return 0; // the queue does not exist yet
        }
    }

    /// <summary>
    /// What the worker did with these events, for the message of a wait that expires. The attempts are told also when
    /// the broker does not answer.
    /// </summary>
    public string Tell(IReadOnlyList<MotorcycleCreatedEvent> events)
    {
        string queue;
        try
        {
            queue = $"{Ready()} ready (without the one that the worker holds), {Consumers()} consumer(s)";
        }
        catch (Exception ex)
        {
            queue = $"could not be read: {ex.GetType().Name}";
        }
        return string.Join(Environment.NewLine,
            [Probe.Tell(events), $"In the queue: {queue}", .. Log.FromWarningUp.Select(line => $"Consumer: {line}")]);
    }

    private T OnBroker<T>(Func<IModel, T> work)
    {
        var factory = new ConnectionFactory
        {
            HostName = _broker.HostName,
            Port = _broker.Port,
            UserName = _broker.UserName,
            Password = _broker.Password,
            VirtualHost = _broker.VirtualHost
        };
        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();
        return work(channel);
    }

    /// <summary>Stops the worker; the queue stays, and <see cref="StartAsync"/> starts another on it.</summary>
    public async Task StopAsync()
    {
        if (_host is null) return;
        await _host.StopAsync();
        _host.Dispose();
        _host = null;
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        Door.Dispose();
    }

    internal sealed class RecordingLogger : ILogger<MotorcycleEventConsumer>
    {
        private readonly ConcurrentQueue<(LogLevel Level, string Text)> _lines = new();

        public IEnumerable<string> Warnings => _lines.Where(line => line.Level == LogLevel.Warning).Select(line => line.Text);

        public IEnumerable<string> FromWarningUp => _lines.Where(line => line.Level >= LogLevel.Warning).Select(line => line.Text);

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            _lines.Enqueue((logLevel, formatter(state, exception)));
    }
}
