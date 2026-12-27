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
                    await ProcessMessageWithRetry(ea);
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

        //MÉTODO COM RETRY E PROTEÇÃO
        private async Task ProcessMessageWithRetry(BasicDeliverEventArgs ea)
        {
            // Read before the first wait: after it, the client of the broker uses this memory for something else
            var message = Encoding.UTF8.GetString(ea.Body.Span);
            var deliveryTag = ea.DeliveryTag;
            var messageId = ea.BasicProperties?.MessageId ?? "unknown";

            _logger.LogInformation("Processing message: {MessageId}", messageId);

            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    //TENTAR PROCESSAR
                    await ProcessMessage(message);

                    //SUCESSO - ACK da mensagem
                    _channel?.BasicAck(deliveryTag, multiple: false);
                    _failures = 0;
                    _logger.LogInformation("Message processed successfully on attempt {Attempt}", attempt);
                    return;
                }
                catch (Exception ex)
                {
                    var next = EventFailure.Decide(ex, attempt);

                    if (next == AfterFailure.KeepInTheQueue)
                    {
                        _failures++;
                        var wait = EventFailure.WaitAfter(_failures);
                        _logger.LogWarning(ex,
                            "The event {MessageId} stays in the queue: its handling failed for a reason that can pass, {Failures} in a row; next attempt in {Wait}",
                            messageId, _failures, wait);
                        await Task.Delay(wait);
                        _channel?.BasicNack(deliveryTag, multiple: false, requeue: true);
                        return;
                    }

                    _logger.LogError(ex, "Error processing message on attempt {Attempt}/{MaxAttempts}",
                        attempt, EventFailure.MaxAttempts);

                    if (next == AfterFailure.SetAside)
                    {
                        //FALHOU TODAS AS TENTATIVAS
                        await HandleFailedMessage(ea, message, ex);
                        return;
                    }

                    // EXPONENTIAL BACKOFF
                    var delay = EventFailure.WaitAfter(attempt);
                    _logger.LogWarning("Retrying in {Delay}ms...", delay.TotalMilliseconds);
                    await Task.Delay(delay);
                }
            }
        }

        //LIDAR COM MENSAGENS QUE FALHARAM TODAS AS TENTATIVAS
        private async Task HandleFailedMessage(BasicDeliverEventArgs ea, string message, Exception lastException)
        {
            _logger.LogError(lastException,
                "Message failed after {MaxAttempts} attempts. Sending to DLQ: {Message}",
                EventFailure.MaxAttempts, message);

            try
            {
                //ENVIAR PARA DEAD LETTER QUEUE
                await SendToDeadLetterQueue(message, lastException.Message);

                //ACK a mensagem original (para remover da fila principal)
                _channel?.BasicAck(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send message to DLQ. NACK and requeue.");

                //ÚLTIMO RECURSO: NACK sem requeue (descarta mensagem)
                _channel?.BasicNack(ea.DeliveryTag, multiple: false, requeue: false);
            }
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