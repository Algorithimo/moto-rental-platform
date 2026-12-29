namespace MotorcycleRental.Application.ExternalServices
{
    /// <summary>
    /// A request that wants to be the first with its key. The id is of this claim and not of the key: a claim that
    /// expired and was taken over can no longer store an answer. It counts until <paramref name="ExpiresAt"/>.
    /// </summary>
    public sealed record IdempotencyClaim(Guid Id, string Scope, string Key, string RequestHash, DateTime ClaimedAt, DateTime ExpiresAt);

    /// <summary>The answer the first request got, as it was sent.</summary>
    public sealed record StoredAnswer(int Status, string? ContentType, string? Location, byte[] Body);

    /// <summary>The request that already has the key; it has no answer while it is still running.</summary>
    public sealed record KeyHolder(string RequestHash, StoredAnswer? Answer);

    /// <summary>The keys of the requests that must not be applied twice, and what the first request with each was answered.</summary>
    public interface IIdempotencyStore
    {
        /// <summary>
        /// Takes the key, when nobody has it or who had it expired, and returns nothing; or returns who has it. Of
        /// requests that arrive together, in any number of processes, one takes the key.
        /// </summary>
        Task<KeyHolder?> ClaimAsync(IdempotencyClaim claim);

        /// <summary>Keeps the answer until the instant given. False when the claim had expired and its key was taken by another request or removed.</summary>
        Task<bool> CompleteAsync(Guid claimId, StoredAnswer answer, DateTime expiresAt);

        /// <summary>Gives the key back, as if it had never been used.</summary>
        Task ReleaseAsync(Guid claimId);

        /// <summary>
        /// Removes at most <paramref name="max"/> keys that expired at <paramref name="expiredUntil"/> or before,
        /// the oldest first, and answers how many. A key that another request holds at that moment is left.
        /// </summary>
        Task<int> RemoveExpiredAsync(DateTime expiredUntil, int max, CancellationToken cancellationToken);
    }
}
