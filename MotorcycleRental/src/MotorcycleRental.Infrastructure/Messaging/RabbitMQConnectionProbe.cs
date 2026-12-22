using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace MotorcycleRental.Infrastructure.Messaging
{
    /// <summary>Asks whether the broker accepts a connection with the configured settings.</summary>
    public class RabbitMQConnectionProbe
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);
        private readonly RabbitMQOptions _options;

        public RabbitMQConnectionProbe(IOptions<RabbitMQOptions> options)
        {
            _options = options.Value;
        }

        public Task<bool> CanConnectAsync(CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                try
                {
                    var factory = new ConnectionFactory
                    {
                        HostName = _options.HostName,
                        Port = _options.Port,
                        UserName = _options.UserName,
                        Password = _options.Password,
                        VirtualHost = _options.VirtualHost,
                        RequestedConnectionTimeout = Timeout,
                        SocketReadTimeout = Timeout,
                        SocketWriteTimeout = Timeout
                    };

                    using var connection = factory.CreateConnection();
                    return connection.IsOpen;
                }
                catch (Exception)
                {
                    return false;
                }
            }, cancellationToken);
        }
    }
}
