using Microsoft.Extensions.Logging;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Infrastructure.Services
{
    public class RetryService : IRetryService 
    {
        private static readonly TimeSpan Delay = TimeSpan.FromSeconds(1);

        private readonly ILogger<RetryService> _logger;
        private readonly TimeProvider _clock;

        public RetryService(ILogger<RetryService> logger, TimeProvider clock)
        {
            _logger = logger;
            _clock = clock;
        }

        public async Task ExecuteAsync(Func<Task> operation)
        {
            const int maxRetries = 3;

            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    await operation();
                    return; //Sucesso
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("🔄 Retry {Attempt}/{MaxRetries} - Erro: {Error}",
                        attempt, maxRetries, ex.Message);

                    if (attempt == maxRetries)
                    {
                        throw; //Última tentativa falhou
                    }

                    await Task.Delay(Delay, _clock);
                }
            }
        }

        public async Task<T> ExecuteAsync<T>(Func<Task<T>> operation)
        {
            const int maxRetries = 3;

            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    return await operation(); //Sucesso
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("🔄 Retry {Attempt}/{MaxRetries} - Erro: {Error}",
                        attempt, maxRetries, ex.Message);

                    if (attempt == maxRetries)
                    {
                        throw; // Última tentativa falhou
                    }

                    await Task.Delay(Delay, _clock);
                }
            }

            throw new InvalidOperationException("Unexpected end of retry loop");
        }
    }
}