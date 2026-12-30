using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.Infrastructure.Repositories
{
    public class PaymentRepository(AppDbContext context) : BaseRepository<Payment>(context), IPaymentRepository
    {
        // One statement with no transaction around it, so the claim is stored before anybody asks the provider
        public async Task<IReadOnlyList<ClaimedCharge>> ClaimDueAsync(DateTime now, DateTime claimedUntil, int max, CancellationToken cancellationToken = default) =>
            await Context.Database
                .SqlQuery<ClaimedCharge>($"""
                    UPDATE "Payments" SET "Attempts" = "Attempts" + 1, "NextAttemptAt" = {claimedUntil}, "UpdatedAt" = {now}
                    WHERE "Id" = ANY(ARRAY(
                        SELECT "Id" FROM "Payments" WHERE "Status" = 'Waiting' AND "NextAttemptAt" <= {now}
                        ORDER BY "NextAttemptAt" LIMIT {max} FOR UPDATE SKIP LOCKED))
                    RETURNING "RentalId", "AmountInCents", "Attempts", "NextAttemptAt" AS "ClaimedUntil"
                    """)
                .ToListAsync(cancellationToken);

        public Task RecordAcceptedAsync(ClaimedCharge claim, DateTime acceptedAt, DateTime nextAttemptAt) =>
            StillWaiting(claim).ExecuteUpdateAsync(p => p
                .SetProperty(x => x.AcceptedAt, acceptedAt)
                .SetProperty(x => x.Attempts, 0)
                .SetProperty(x => x.LastError, (string?)null)
                .SetProperty(x => x.NextAttemptAt, nextAttemptAt)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow));

        public Task RecordRefusedAsync(ClaimedCharge claim, string error) =>
            StillWaiting(claim).ExecuteUpdateAsync(p => p
                .SetProperty(x => x.Status, PaymentStatus.Refused)
                .SetProperty(x => x.LastError, error)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow));

        public Task RecordFailedAsync(ClaimedCharge claim, string error, DateTime nextAttemptAt) =>
            StillWaiting(claim).Where(p => p.NextAttemptAt == claim.ClaimedUntil)
                .ExecuteUpdateAsync(p => p
                    .SetProperty(x => x.LastError, error)
                    .SetProperty(x => x.NextAttemptAt, nextAttemptAt)
                    .SetProperty(x => x.UpdatedAt, DateTime.UtcNow));

        private IQueryable<Payment> StillWaiting(ClaimedCharge claim) =>
            DbSet.Where(p => p.RentalId == claim.RentalId && p.Status == PaymentStatus.Waiting);
    }
}
