using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Infrastructure.Messaging
{
    /// <summary>Removes the events sent long ago, in a loop of its own, apart from the one that sends.</summary>
    public class SentEventsRemovalService(
        IServiceScopeFactory scopes,
        OutboxSettings settings,
        TimeProvider clock,
        ILogger<SentEventsRemovalService> logger) : BackgroundService
    {
        private const int Round = 500;

        private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Yield();

            while (!stoppingToken.IsCancellationRequested)
            {
                // a full round may have left some behind
                if (await RemoveAsync(stoppingToken) < Round)
                {
                    await Task.Delay(Interval, clock, stoppingToken);
                }
            }
        }

        private async Task<int> RemoveAsync(CancellationToken stoppingToken)
        {
            try
            {
                using var scope = scopes.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Outbox
                    .RemoveSentAsync(clock.GetUtcNow().UtcDateTime - settings.RemoveSentAfter, Round, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "The sent events could not be removed; it is tried again later");
                return 0;
            }
        }
    }
}
