using Microsoft.Extensions.Diagnostics.HealthChecks;
using MotorcycleRental.Infrastructure.Messaging;

namespace MotorcycleRental.Api.Health
{
    /// <summary>Ready only when the configured broker accepts a connection. Registered when a broker is configured.</summary>
    public class BrokerHealthCheck : IHealthCheck
    {
        private readonly RabbitMQConnectionProbe _probe;

        public BrokerHealthCheck(RabbitMQConnectionProbe probe)
        {
            _probe = probe;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            return await _probe.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("The broker does not accept a connection");
        }
    }
}
