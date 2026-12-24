using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.ExternalServices;

namespace MotorcycleRental.Infrastructure.Services
{
    /// <summary>
    /// Tries an operation again when it failed for a reason that can pass (see <see cref="TransientFailures"/>), up to
    /// three attempts one second apart. Any other failure is thrown at once, on the attempt that met it. The wait is
    /// asked of the clock, so a test does not wait.
    /// </summary>
    public class RetryService : IRetryService
    {
        private const int MaxAttempts = 3;
        private static readonly TimeSpan Delay = TimeSpan.FromSeconds(1);

        private readonly ILogger<RetryService> _logger;
        private readonly TimeProvider _clock;

        public RetryService(ILogger<RetryService> logger, TimeProvider clock)
        {
            _logger = logger;
            _clock = clock;
        }

        public Task ExecuteAsync(Func<Task> operation) =>
            ExecuteAsync(async () => { await operation(); return true; });

        public async Task<T> ExecuteAsync<T>(Func<Task<T>> operation)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    return await operation();
                }
                catch (Exception ex) when (attempt < MaxAttempts && TransientFailures.IsTransient(ex))
                {
                    _logger.LogWarning(ex, "Attempt {Attempt} of {MaxAttempts} failed for a passing reason; trying again", attempt, MaxAttempts);
                    await Task.Delay(Delay, _clock);
                }
            }
        }
    }
}
