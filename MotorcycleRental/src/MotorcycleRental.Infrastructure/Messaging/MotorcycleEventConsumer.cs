using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Domain.Events;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace MotorcycleRental.Infrastructure.Messaging
{
    public class MotorcycleEventConsumer : BackgroundService
    {
        private readonly RabbitMQOptions _options;
        private readonly ILogger<MotorcycleEventConsumer> _logger;
        private readonly IServiceProvider _serviceProvider;
        private IConnection? _connection;
        private IModel? _channel;

        // When the connection drops, the broker delivers again an event that is still being handled
        private readonly SemaphoreSlim _oneAtATime = new(1);

        // Failures in a row that can pass, of any event: back to zero when an event leaves the queue
        private int _failures;

        public MotorcycleEventConsumer(
            IOptions<RabbitMQOptions> options,
            ILogger<MotorcycleEventConsumer> logger,
            IServiceProvider serviceProvider)
        {
            _options = options.Value;
            _logger = logger;
            _serviceProvider = serviceProvider;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Yield();

            try
            {
                InitializeRabbitMQ();

                var consumer = new EventingBasicConsumer(_channel);
                consumer.Received += async (model, ea) =>
                {
                    await HandleAsync(ea, stoppingToken);
                };

                // One event at a time: the others wait in the queue, also behind one that is tried again
                _channel!.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);
                _channel.BasicConsume(
                    queue: _options.QueueName,
                    autoAck: false,
                    consumer: consumer
                );

                _logger.LogInformation("Motorcycle Event Consumer started");

                while (!stoppingToken.IsCancellationRequested)
                {
                    await Task.Delay(1000, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fatal error in MotorcycleEventConsumer");
                throw;
            }
        }

        /// <summary>
        /// Handles one delivery and tells the broker what became of it. No exception leaves here: the event Received
        /// waits for nobody, so an exception would end the process. An event the broker was told nothing about is
        /// delivered again.
        /// </summary>
        private async Task HandleAsync(BasicDeliverEventArgs delivery, CancellationToken stopping)
        {
            // Read before the first wait: after it, the client of the broker uses this memory for something else
            var message = Encoding.UTF8.GetString(delivery.Body.Span);
            var messageId = delivery.BasicProperties?.MessageId ?? "unknown";

            try
            {
                await _oneAtATime.WaitAsync(stopping);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                _logger.LogInformation("Processing message: {MessageId}", messageId);

                if (await IsDoneWithAsync(message, messageId, stopping))
                {
                    _channel!.BasicAck(delivery.DeliveryTag, multiple: false);
                }
                else
                {
                    _channel!.BasicNack(delivery.DeliveryTag, multiple: false, requeue: true);
                }
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                _logger.LogInformation("The worker stops before the event {MessageId} is finished; the broker keeps it", messageId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "The broker could not be told what became of the event {MessageId}; it delivers it again", messageId);
            }
            finally
            {
                _oneAtATime.Release();
            }
        }

        /// <summary>True when the event leaves the queue: it was handled, or set aside. False, after a wait, when it stays.</summary>
        private async Task<bool> IsDoneWithAsync(string message, string messageId, CancellationToken stopping)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await ProcessMessage(message);

                    _failures = 0;
                    _logger.LogInformation("Message processed successfully on attempt {Attempt}", attempt);
                    return true;
                }
                catch (Exception ex)
                {
                    // A worker that stops closes what the handling needs: such a failure says nothing about the event
                    stopping.ThrowIfCancellationRequested();

                    switch (EventFailure.Decide(ex, attempt))
                    {
                        case AfterFailure.KeepInTheQueue:
                            await WaitInTheQueueAsync(ex, messageId, stopping);
                            return false;

                        case AfterFailure.SetAside:
                            _logger.LogError(ex, "Message failed after {MaxAttempts} attempts. Sending to DLQ: {Message}",
                                EventFailure.MaxAttempts, message);
                            await SendToDeadLetterQueue(message, ex.Message);
                            _failures = 0;
                            return true;

                        default:
                            var wait = EventFailure.WaitAfter(attempt);
                            _logger.LogError(ex, "Error processing message on attempt {Attempt}/{MaxAttempts}; retrying in {Wait}",
                                attempt, EventFailure.MaxAttempts, wait);
                            await Task.Delay(wait, stopping);
                            break;
                    }
                }
            }
        }

        private async Task WaitInTheQueueAsync(Exception error, string messageId, CancellationToken stopping)
        {
            _failures++;
            var wait = EventFailure.WaitAfter(_failures);
            _logger.LogWarning(error,
                "The event {MessageId} stays in the queue: it failed for a reason that can pass, {Failures} in a row; next attempt in {Wait}",
                messageId, _failures, wait);
            await Task.Delay(wait, stopping);
        }

        // DEAD LETTER QUEUE
        private Task SendToDeadLetterQueue(string originalMessage, string errorMessage)
        {
            try
            {
                var dlqMessage = new
                {
                    OriginalMessage = originalMessage,
                    ErrorMessage = errorMessage,
                    FailedAt = DateTime.UtcNow,
                    Attempts = EventFailure.MaxAttempts
                };

                var dlqBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(dlqMessage));
                var dlqProperties = _channel!.CreateBasicProperties();
                dlqProperties.Persistent = true;

                // Publicar na DLQ (você precisa criar essa fila)
                _channel.BasicPublish(
                    exchange: _options.ExchangeName,
                    routingKey: "motorcycle.failed", // Routing key para DLQ
                    basicProperties: dlqProperties,
                    body: dlqBody
                );
                return Task.CompletedTask;

            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send message to Dead Letter Queue");
                throw;
            }
        }

        // PROCESSAR MENSAGEM
        private async Task ProcessMessage(string message)
        {
            var motorcycleCreatedEvent = JsonSerializer.Deserialize<MotorcycleCreatedEvent>(message, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            if (motorcycleCreatedEvent == null)
            {
                _logger.LogWarning("Message with no event in it: nothing to handle");
                return;
            }

            // The rule is in the application; this class only carries the message from RabbitMQ to it
            using var scope = _serviceProvider.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<IMotorcycleCreatedHandler>();
            var outcome = await handler.HandleAsync(motorcycleCreatedEvent);

            _logger.LogInformation("Motorcycle created event {EventId} handled: {Outcome}", motorcycleCreatedEvent.Id, outcome);
        }

        private void InitializeRabbitMQ()
        {
            var factory = new ConnectionFactory
            {
                HostName = _options.HostName,
                Port = _options.Port,
                UserName = _options.UserName,
                Password = _options.Password,
                VirtualHost = _options.VirtualHost
            };

            _connection = factory.CreateConnection();
            _channel = _connection.CreateModel();

            // Declarar exchange
            _channel.ExchangeDeclare(
                exchange: _options.ExchangeName,
                type: ExchangeType.Topic,
                durable: true,
                autoDelete: false
            );

            // Declarar fila principal
            _channel.QueueDeclare(
                queue: _options.QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false
            );

            // DECLARAR DEAD LETTER QUEUE
            _channel.QueueDeclare(
                queue: "motorcycle.failed.dlq",
                durable: true,
                exclusive: false,
                autoDelete: false
            );

            // Bind da fila principal
            _channel.QueueBind(
                queue: _options.QueueName,
                exchange: _options.ExchangeName,
                routingKey: _options.RoutingKey
            );

            // BIND DA DLQ
            _channel.QueueBind(
                queue: "motorcycle.failed.dlq",
                exchange: _options.ExchangeName,
                routingKey: "motorcycle.failed"
            );

            _logger.LogInformation("RabbitMQ Consumer initialized with DLQ support");
        }

        public override void Dispose()
        {
            _channel?.Close();
            _channel?.Dispose();
            _connection?.Close();
            _connection?.Dispose();

            base.Dispose();
            _logger.LogInformation("MotorcycleEventConsumer disposed");
        }
    }
}