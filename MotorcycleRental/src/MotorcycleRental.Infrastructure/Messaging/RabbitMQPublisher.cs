using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Application.ExternalServices;
using RabbitMQ.Client;

namespace MotorcycleRental.Infrastructure.Messaging
{
    /// <summary>
    /// Publishes to RabbitMQ and returns only when the broker confirmed that the message is in a queue. A message that
    /// was lost on the way, or that no queue receives, is an exception, so the caller knows it has to try again.
    /// </summary>
    public class RabbitMQPublisher : IMessagePublisher, IDisposable
    {
        private readonly RabbitMQOptions _options;
        private readonly ILogger<RabbitMQPublisher> _logger;
        private readonly object _connecting = new();
        private IConnection? _connection;

        public RabbitMQPublisher(
            IOptions<RabbitMQOptions> options,
            ILogger<RabbitMQPublisher> logger)
        {
            _options = options.Value;
            _logger = logger;
        }

        private static readonly JsonSerializerOptions MessageJson = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        public Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent
        {
            var messageBody = JsonSerializer.Serialize(message, MessageJson);

            var body = Encoding.UTF8.GetBytes(messageBody);
            var actualRoutingKey = routingKey ?? _options.RoutingKey;

            // the span of who publishes, which knows no broker
            Activity.Current?
                .SetTag("messaging.system.name", "rabbitmq")
                .SetTag("messaging.destination.name", $"{_options.ExchangeName}:{actualRoutingKey}");

            Connection().PublishConfirmed(_options.ExchangeName, actualRoutingKey, body, properties =>
            {
                properties.MessageId = message.Id.ToString();
                properties.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                properties.Type = typeof(T).Name;
            });

            _logger.LogInformation(
                "Message published: {MessageType} with Id {MessageId} to exchange {Exchange} with routing key {RoutingKey}",
                typeof(T).Name,
                message.Id,
                _options.ExchangeName,
                actualRoutingKey
            );

            return Task.CompletedTask;
        }

        /// <summary>
        /// Connects at the first publication; a failure is thrown and the next publication tries again. Once made, the
        /// connection recovers by itself when it drops, and publishing fails until it does.
        /// </summary>
        private IConnection Connection()
        {
            lock (_connecting)
            {
                if (_connection is not null)
                {
                    return _connection;
                }

                var factory = new ConnectionFactory
                {
                    HostName = _options.HostName,
                    Port = _options.Port,
                    UserName = _options.UserName,
                    Password = _options.Password,
                    VirtualHost = _options.VirtualHost
                };

                var connection = factory.CreateConnection();
                try
                {
                    using var channel = connection.CreateModel();
                    channel.ExchangeDeclare(
                        exchange: _options.ExchangeName,
                        type: ExchangeType.Topic,
                        durable: true,
                        autoDelete: false
                    );
                }
                catch
                {
                    connection.Dispose();
                    throw;
                }

                _logger.LogInformation("RabbitMQ Publisher connected successfully");
                return _connection = connection;
            }
        }

        public void Dispose()
        {
            try
            {
                _connection?.Close();
                _connection?.Dispose();

                _logger.LogInformation("RabbitMQ Publisher disconnected");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error disposing RabbitMQ connection");
            }
            GC.SuppressFinalize(this);
        }
    }
}
