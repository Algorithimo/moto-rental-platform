using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Application.Payments
{
    /// <summary>Reads how the charges are now. It works whether or not anything is asking for them.</summary>
    public class PaymentStateReader(IUnitOfWork unitOfWork, TimeProvider clock)
    {
        public async Task<PaymentState> ReadAsync(CancellationToken cancellationToken = default)
        {
            var line = await unitOfWork.Payments.ReadLineAsync(cancellationToken);
            return new PaymentState(line.Waiting, AgeOf(line.OldestCreatedAt), line.MostAttempts, line.Refused,
                line.Unconfirmed, AgeOf(line.OldestAcceptedAt));
        }

        private TimeSpan AgeOf(DateTime? since) => since is { } instant ? OutboxState.AgeOf(instant, clock) : TimeSpan.Zero;
    }
}
