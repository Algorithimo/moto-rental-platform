using Microsoft.Extensions.Diagnostics.HealthChecks;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.Api.Health
{
    /// <summary>Ready only when the database accepts a connection.</summary>
    public class DatabaseHealthCheck : IHealthCheck
    {
        private readonly AppDbContext _dbContext;

        public DatabaseHealthCheck(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            return await _dbContext.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("The database does not accept a connection");
        }
    }
}
