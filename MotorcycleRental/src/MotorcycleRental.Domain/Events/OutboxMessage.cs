using MotorcycleRental.Domain.Entities;

namespace MotorcycleRental.Domain.Events
{
    /// <summary>
    /// An event waiting to be sent, stored in the same transaction as the fact it tells. Its id is the id of the
    /// event, so whoever receives the event twice recognises it.
    /// </summary>
    public class OutboxMessage : BaseEntity
    {
        public const int MaxErrorLength = 500;

        public string Type { get; private set; } = null!;
        public string Payload { get; private set; } = null!;
        public DateTime OccurredAt { get; private set; }

        /// <summary>The place in the line, given by the database when the row is stored.</summary>
        public long Position { get; private set; }

        /// <summary>When the event was sent; null while it is waiting.</summary>
        public DateTime? SentAt { get; private set; }

        public int Attempts { get; private set; }

        /// <summary>Why the last failed attempt failed. It is kept after the event is sent.</summary>
        public string? LastError { get; private set; }

        protected OutboxMessage() { } // EF Core

        public OutboxMessage(Guid eventId, string type, string payload, DateTime occurredAt)
        {
            Id = eventId;
            Type = type;
            Payload = payload;
            OccurredAt = occurredAt;
        }

        public void MarkAsSent(DateTime sentAt)
        {
            Attempts++;
            SentAt = sentAt;
        }

        public void MarkAsFailed(string error)
        {
            Attempts++;
            LastError = error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
        }
    }
}
