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

        /// <summary>The length of a <c>traceparent</c> of W3C, version 00.</summary>
        public const int TraceParentLength = 55;

        public string Type { get; private set; } = null!;
        public string Payload { get; private set; } = null!;
        public DateTime OccurredAt { get; private set; }

        /// <summary>The trace of the request that stored the event, which ended long before the event is sent (D275); null when there was none.</summary>
        public string? TraceParent { get; private set; }

        /// <summary>The place in the line, given by the database when the row is stored.</summary>
        public long Position { get; private set; }

        /// <summary>When the event was sent; null while it is waiting.</summary>
        public DateTime? SentAt { get; private set; }

        public int Attempts { get; private set; }

        /// <summary>Why the last failed attempt failed. It is kept after the event is sent.</summary>
        public string? LastError { get; private set; }

        protected OutboxMessage() { } // EF Core

        public OutboxMessage(Guid eventId, string type, string payload, DateTime occurredAt, string? traceParent = null)
        {
            Id = eventId;
            Type = type;
            Payload = payload;
            OccurredAt = occurredAt;
            TraceParent = traceParent;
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
