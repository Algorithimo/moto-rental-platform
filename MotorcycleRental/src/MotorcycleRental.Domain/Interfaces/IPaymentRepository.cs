using MotorcycleRental.Domain.Entities;

namespace MotorcycleRental.Domain.Interfaces
{
    /// <summary>
    /// The charges and who asks for them. No transaction is held while the provider is asked: a charge is claimed for a
    /// time, in a statement of its own, and what the provider answered is recorded in another (ADR 0012).
    /// </summary>
    public interface IPaymentRepository : IBaseRepository<Payment>
    {
        /// <summary>
        /// Takes at most <paramref name="max"/> charges that are due, the ones due for longer first, and counts the
        /// attempt. Nobody else takes them before <paramref name="claimedUntil"/>, and callers do not wait for each
        /// other. The order of the answer is not promised.
        /// </summary>
        Task<IReadOnlyList<ClaimedCharge>> ClaimDueAsync(DateTime now, DateTime claimedUntil, int max, CancellationToken cancellationToken = default);

        // The three below write only while the payment waits, so what another process decided is never undone. They
        // take no cancellation: an answer that arrived is recorded also when the worker is told to stop.

        /// <summary>The provider has the charge. It is asked for again at <paramref name="nextAttemptAt"/> if no confirmation comes.</summary>
        Task RecordAcceptedAsync(ClaimedCharge claim, DateTime acceptedAt, DateTime nextAttemptAt);

        /// <summary>The provider refused the charge for good: it is not asked for again.</summary>
        Task RecordRefusedAsync(ClaimedCharge claim, string reason);

        /// <summary>The request failed. Nothing is written when somebody else claimed the charge after this claim ended.</summary>
        Task RecordFailedAsync(ClaimedCharge claim, string reason, DateTime nextAttemptAt);

        /// <summary>
        /// Pays the payment of the rental, when this is its amount and it is not paid yet, in one statement: of two events
        /// together one pays. It takes no cancellation: it ends also when who sent the event left.
        /// </summary>
        Task<PaymentConfirmation> ConfirmAsync(Guid rentalId, long amountInCents, string eventId, DateTime confirmedAt);

        /// <summary>How the charges are at one instant. It takes no lock.</summary>
        Task<PaymentLine> ReadLineAsync(CancellationToken cancellationToken = default);
    }

    /// <summary>A charge taken to be asked for: <paramref name="Attempts"/> counts this one too.</summary>
    public sealed record ClaimedCharge(Guid RentalId, long AmountInCents, int Attempts, DateTime ClaimedUntil);

    public enum ConfirmationOutcome
    {
        PaidNow,
        AlreadyPaid,

        /// <summary>Nothing was changed: the amount due is another, whether it was paid or not.</summary>
        AnotherAmount,
        NoPayment
    }

    /// <summary>What a confirmation did, and the amount due when there is a payment and it was not paid by this one.</summary>
    public sealed record PaymentConfirmation(ConfirmationOutcome Outcome, long? AmountDueInCents = null);

    /// <summary>
    /// How many charges the provider never accepted, when the oldest of them was stored and the largest number of
    /// attempts among them; how many it refused for good; and how many it accepted and did not confirm, with when the
    /// oldest of them was accepted.
    /// </summary>
    public sealed record PaymentLine(int Waiting, DateTime? OldestCreatedAt, int MostAttempts, int Refused, int Unconfirmed, DateTime? OldestAcceptedAt);
}
