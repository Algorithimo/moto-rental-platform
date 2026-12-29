using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.Infrastructure.Idempotency
{
    /// <summary>
    /// The keys in a table of PostgreSQL. It shares the connection of the request and nothing else: every write is a
    /// statement of its own, so what a failed operation left in the unit of work is never saved from here.
    /// </summary>
    public class IdempotencyStore(AppDbContext context) : IIdempotencyStore
    {
        private const int Attempts = 3;

        public async Task<KeyHolder?> ClaimAsync(IdempotencyClaim claim)
        {
            for (var attempt = 0; attempt < Attempts; attempt++)
            {
                // One statement, so that nothing comes between looking and writing: the unique index lets one insert
                // through, and a row that expired is taken over whole, by one request.
                var taken = await context.Database.ExecuteSqlAsync($"""
                    INSERT INTO "IdempotencyKeys" AS held ("Id", "Scope", "Key", "RequestHash", "ClaimedAt", "ExpiresAt")
                    VALUES ({claim.Id}, {claim.Scope}, {claim.Key}, {claim.RequestHash}, {claim.ClaimedAt}, {claim.ExpiresAt})
                    ON CONFLICT ("Scope", "Key") DO UPDATE
                    SET "Id" = excluded."Id", "RequestHash" = excluded."RequestHash", "ClaimedAt" = excluded."ClaimedAt",
                        "ExpiresAt" = excluded."ExpiresAt", "Status" = NULL, "ContentType" = NULL, "Location" = NULL, "Body" = NULL
                    WHERE held."ExpiresAt" <= excluded."ClaimedAt"
                    """) == 1;
                if (taken) return null;

                var row = await context.IdempotencyKeys.AsNoTracking()
                    .SingleOrDefaultAsync(r => r.Scope == claim.Scope && r.Key == claim.Key);
                if (row is not null) return HolderOf(row);

                // the key was given back between the two statements: it is free again
            }

            // others keep taking it and giving it back: it is in use
            return new KeyHolder(claim.RequestHash, null);
        }

        public async Task<bool> CompleteAsync(Guid claimId, StoredAnswer answer, DateTime expiresAt) =>
            await context.IdempotencyKeys.Where(r => r.Id == claimId).ExecuteUpdateAsync(row => row
                .SetProperty(r => r.Status, answer.Status)
                .SetProperty(r => r.ContentType, answer.ContentType)
                .SetProperty(r => r.Location, answer.Location)
                .SetProperty(r => r.Body, answer.Body)
                .SetProperty(r => r.ExpiresAt, expiresAt)) == 1;

        public Task ReleaseAsync(Guid claimId) => context.IdempotencyKeys.Where(r => r.Id == claimId).ExecuteDeleteAsync();

        // One statement. FOR UPDATE reads the condition again on a row that changed meanwhile, so a key taken over or
        // completed is left; SKIP LOCKED waits for no request; the array is computed once, so the limit holds.
        public Task<int> RemoveExpiredAsync(DateTime expiredUntil, int max, CancellationToken cancellationToken) =>
            context.Database.ExecuteSqlAsync($"""
                DELETE FROM "IdempotencyKeys" WHERE "Id" = ANY(ARRAY(
                    SELECT "Id" FROM "IdempotencyKeys" WHERE "ExpiresAt" <= {expiredUntil}
                    ORDER BY "ExpiresAt" LIMIT {max} FOR UPDATE SKIP LOCKED))
                """, cancellationToken);

        private static KeyHolder HolderOf(IdempotencyRecord row) =>
            new(row.RequestHash, row.Status is { } status ? new StoredAnswer(status, row.ContentType, row.Location, row.Body!) : null);
    }
}
