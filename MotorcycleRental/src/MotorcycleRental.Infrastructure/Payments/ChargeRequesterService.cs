using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Infrastructure.Payments
{
    /// <summary>
    /// Asks for the charges that are due, again and again while the process lives. What an answer means is in the
    /// application; this class repeats it, waits in between, and keeps one failure from stopping the rest.
    /// </summary>
    public class ChargeRequesterService(
        IServiceScopeFactory scopes,
        PaymentSettings settings,
        TimeProvider clock,
        ILogger<ChargeRequesterService> logger) : BackgroundService
    {
        /// <summary>Who records the traces listens to this name.</summary>
        public const string SourceName = "MotorcycleRental.Charges";

        /// <summary>The name of the trace of one request for a charge, which has no id of a record (D261).</summary>
        internal const string SpanName = "ask for charge";

        private static readonly ActivitySource Traces = new(SourceName);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Yield();

            if (settings.Url is null)
            {
                logger.LogWarning("No payment provider is configured (" + PaymentSettings.ProviderKey + "): the charges wait");
                return;
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                IReadOnlyList<ClaimedCharge> claimed;
                try
                {
                    claimed = await InAScopeAsync(requester => requester.ClaimAsync(stoppingToken));
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "The charges that are due could not be read; it is tried again");
                    await Task.Delay(settings.FirstRetryDelay, clock, stoppingToken);
                    continue;
                }

                // Together, so that a provider that does not answer one costs the round one time limit and not ten
                await Task.WhenAll(claimed.Select(claim => AskAsync(claim, stoppingToken)));

                if (claimed.Count < settings.BatchSize)
                {
                    await Task.Delay(settings.PollingInterval, clock, stoppingToken);
                }
            }
        }

        private async Task AskAsync(ClaimedCharge claim, CancellationToken stoppingToken)
        {
            // A trace of its own for each request (D285): every line about it, the one below too, has its identifier
            using var span = Traces.StartActivity(SpanName);

            try
            {
                await InAScopeAsync(async requester =>
                {
                    await requester.AskAsync(claim, stoppingToken);
                    return true;
                });
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Nothing is known of this charge: its claim ends by itself, and the next worker asks for it
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "The answer about the charge of rental {RentalId} could not be recorded; it is asked for again", claim.RentalId);
            }
        }

        // A scope for each: one context of the database serves one operation at a time
        private async Task<T> InAScopeAsync<T>(Func<ChargeRequester, Task<T>> work)
        {
            await using var scope = scopes.CreateAsyncScope();
            return await work(scope.ServiceProvider.GetRequiredService<ChargeRequester>());
        }
    }
}
