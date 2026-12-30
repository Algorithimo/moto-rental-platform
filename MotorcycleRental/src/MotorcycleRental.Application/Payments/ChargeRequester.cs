using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Application.Payments
{
    /// <summary>
    /// Asks the provider for the charges that are due and records what it answered. No transaction is open while the
    /// provider is asked: the charge is claimed before, for longer than a request may take.
    /// </summary>
    public class ChargeRequester
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPaymentProvider _provider;
        private readonly PaymentSettings _settings;
        private readonly TimeProvider _clock;
        private readonly ILogger<ChargeRequester> _logger;

        public ChargeRequester(
            IUnitOfWork unitOfWork,
            IPaymentProvider provider,
            PaymentSettings settings,
            TimeProvider clock,
            ILogger<ChargeRequester> logger)
        {
            _unitOfWork = unitOfWork;
            _provider = provider;
            _settings = settings;
            _clock = clock;
            _logger = logger;
        }

        /// <summary>Takes a batch of the charges that are due. Each is this worker's until a request surely ended.</summary>
        public Task<IReadOnlyList<ClaimedCharge>> ClaimAsync(CancellationToken stopping)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            return _unitOfWork.Payments.ClaimDueAsync(now, now + _settings.AttemptTimeout + _settings.FirstRetryDelay, _settings.BatchSize, stopping);
        }

        /// <summary>Asks for one charge and records the answer, also one that arrives when the worker was told to stop.</summary>
        public async Task AskAsync(ClaimedCharge claim, CancellationToken stopping)
        {
            var answer = await _provider.AskAsync(claim.RentalId, claim.AmountInCents, stopping);
            var now = _clock.GetUtcNow().UtcDateTime;

            switch (answer.Outcome)
            {
                case ChargeOutcome.Accepted:
                    await _unitOfWork.Payments.RecordAcceptedAsync(claim, now, now + _settings.AskAgainAfter);
                    _logger.LogInformation("The provider accepted the charge of rental {RentalId}: {Detail}", claim.RentalId, answer.Detail);
                    break;
                case ChargeOutcome.RefusedForGood:
                    await _unitOfWork.Payments.RecordRefusedAsync(claim, answer.Detail);
                    _logger.LogWarning("The provider refused the charge of rental {RentalId} for good", claim.RentalId);
                    break;
                default:
                    await _unitOfWork.Payments.RecordFailedAsync(claim, answer.Detail, now + GrowingWait.After(claim.Attempts, _settings.FirstRetryDelay, _settings.MaxRetryDelay));
                    // Refused for what we sent, it goes on failing until somebody corrects a setting
                    _logger.Log(answer.Outcome == ChargeOutcome.RequestRefused ? LogLevel.Error : LogLevel.Warning,
                        "The charge of rental {RentalId} was not accepted in attempt {Attempts}: {Detail}", claim.RentalId, claim.Attempts, answer.Detail);
                    break;
            }
        }
    }
}
