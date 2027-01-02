using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Domain.Events
{
    /// <summary>
    /// A change that the open screens are told of (ADR 0012). No code makes one: triggers of the database write it in the
    /// statement that stores the fact (D304), with the time of its clock in <see cref="BaseEntity.CreatedAt"/>.
    /// </summary>
    public class LiveChange(LiveChangeKind kind, Guid recordId, PaymentStatus? paymentStatus = null, bool? available = null, string? subject = null) : BaseEntity
    {
        public LiveChangeKind Kind { get; private set; } = kind;

        /// <summary>The rental of a payment, the motorcycle, or the notification.</summary>
        public Guid RecordId { get; private set; } = recordId;

        /// <summary>The new state of the payment; null in the other kinds.</summary>
        public PaymentStatus? PaymentStatus { get; private set; } = paymentStatus;

        /// <summary>Whether the motorcycle can be rented; null in the other kinds.</summary>
        public bool? Available { get; private set; } = available;

        /// <summary>The person who is told of a payment, by the id of the identity provider; null in the other kinds.</summary>
        public string? Subject { get; private set; } = subject;
    }
}
