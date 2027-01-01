using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.Domain.Entities
{
    /// <summary>
    /// The charge of a returned rental, stored in the same commit as the return. The worker asks the provider for it;
    /// what each answer changes is written by the repository, in one statement (ADR 0012).
    /// </summary>
    public class Payment : BaseEntity
    {
        public const int MaxErrorLength = 500;

        public Guid RentalId { get; private set; }
        public long AmountInCents { get; private set; }
        public PaymentStatus Status { get; private set; }

        /// <summary>Requests since the last one that was accepted, the one in progress included.</summary>
        public int Attempts { get; private set; }

        /// <summary>Why the last request failed; null after one that was accepted.</summary>
        public string? LastError { get; private set; }

        /// <summary>When the provider may be asked (again). A time of the system, not a day of the business.</summary>
        public DateTime NextAttemptAt { get; private set; }

        /// <summary>When the provider first accepted the charge: a repeat does not move it (D278). That is not a payment.</summary>
        public DateTime? AcceptedAt { get; private set; }

        /// <summary>The event of the provider that paid it; null while it is not paid.</summary>
        public string? EventId { get; private set; }

        /// <summary>When the platform recorded that it was paid.</summary>
        public DateTime? ConfirmedAt { get; private set; }

        private Payment() { } // EF Core

        /// <summary>The only way to make one: the amount is the one of the rental, and no caller can choose it.</summary>
        public static Payment For(Rental rental) => new()
        {
            RentalId = rental.Id,
            AmountInCents = (long)((rental.FinalAmount ?? throw new InvalidDomainOperationException("Rental was not returned")) * 100),
            Status = PaymentStatus.Waiting,
            NextAttemptAt = DateTime.UtcNow
        };
    }
}
