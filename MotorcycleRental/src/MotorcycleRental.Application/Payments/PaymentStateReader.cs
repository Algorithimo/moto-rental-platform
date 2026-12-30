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
            var age = line.OldestCreatedAt is { } createdAt ? OutboxState.AgeOf(createdAt, clock) : TimeSpan.Zero;
            return new PaymentState(line.Waiting, age, line.MostAttempts, line.Refused);
        }
    }
}
