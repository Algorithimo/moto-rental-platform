namespace MotorcycleRental.Infrastructure.Data
{
    /// <summary>
    /// The row of a key: who claimed it and, once the operation ended, the answer. It is no entity of the business and
    /// belongs to no unit of work.
    /// </summary>
    public class IdempotencyRecord
    {
        public Guid Id { get; init; }
        public required string Scope { get; init; }
        public required string Key { get; init; }
        public required string RequestHash { get; init; }
        public DateTime ClaimedAt { get; init; }

        /// <summary>After this instant the row counts for nothing: the end of the claim, and then of the answer.</summary>
        public DateTime ExpiresAt { get; init; }

        /// <summary>Null while the operation runs.</summary>
        public int? Status { get; init; }
        public string? ContentType { get; init; }
        public string? Location { get; init; }
        public byte[]? Body { get; init; }
    }
}
