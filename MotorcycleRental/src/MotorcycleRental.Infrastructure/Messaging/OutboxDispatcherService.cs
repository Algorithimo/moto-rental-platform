using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.Outbox;

namespace MotorcycleRental.Infrastructure.Messaging
{
    /// <summary>
    /// Runs the dispatcher of the outbox again and again while the process lives. What is sent, and what a failure
    /// does, is in the application; this class only repeats it and waits in between. It knows no broker.
    /// </summary>
    public class OutboxDispatcherService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly OutboxSettings _settings;
        private readonly TimeProvider _clock;
        private readonly ILogger<OutboxDispatcherService> _logger;

        public OutboxDispatcherService(
            IServiceScopeFactory scopes,
            OutboxSettings settings,
            TimeProvider clock,
            ILogger<OutboxDispatcherService> logger)
        {
            _scopes = scopes;
            _settings = settings;
            _clock = clock;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Yield();

            var failures = 0;
            while (!stoppingToken.IsCancellationRequested)
            {
                var round = await RunAsync(stoppingToken);
                failures = round.Failed ? failures + 1 : 0;

                if (!round.MayHaveMore)
                {
                    await Task.Delay(_settings.WaitAfter(failures), _clock, stoppingToken);
                }
            }
        }

        private async Task<DispatchResult> RunAsync(CancellationToken stoppingToken)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                // The database did not answer, or what was sent could not be marked: the events are still waiting
                _logger.LogError(ex, "The outbox could not be read or written; it is tried again");
                return new DispatchResult(0, Failed: true, MayHaveMore: false);
            }
        }
    }
}
