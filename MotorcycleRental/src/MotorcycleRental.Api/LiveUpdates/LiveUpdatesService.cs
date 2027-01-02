using MotorcycleRental.Application.LiveUpdates;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Api.LiveUpdates
{
    /// <summary>
    /// Runs the rounds of this instance. It is in the API and not in the worker because only here are the connections, and
    /// each instance reads for its own (ADR 0012).
    /// </summary>
    public sealed class LiveUpdatesService(
        IServiceScopeFactory scopes,
        LiveChangeRound round,
        LiveConnections connections,
        LiveUpdatesSettings settings) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (connections.Count == 0)
                {
                    round.StartAgain();
                }
                else
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await round.RunAsync(scope.ServiceProvider.GetRequiredService<IUnitOfWork>(), stoppingToken);
                }

                await Task.Delay(settings.PollingInterval, stoppingToken);
            }
        }
    }
}
