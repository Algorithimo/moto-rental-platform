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
                .SetProperty(x => x.AcceptedAt, x => x.AcceptedAt ?? acceptedAt)
                .SetProperty(x => x.Attempts, 0)
                .SetProperty(x => x.LastError, (string?)null)
                .SetProperty(x => x.NextAttemptAt, nextAttemptAt)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow));

        // A trigger tells the driver, as when it is paid (D304)
        public Task RecordRefusedAsync(ClaimedCharge claim, string reason) =>
            StillWaiting(claim).ExecuteUpdateAsync(p => p
                .SetProperty(x => x.Status, PaymentStatus.Refused)
                .SetProperty(x => x.LastError, reason)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow));

        public Task RecordFailedAsync(ClaimedCharge claim, string reason, DateTime nextAttemptAt) =>
            StillWaiting(claim).Where(p => p.NextAttemptAt == claim.ClaimedUntil)
                .ExecuteUpdateAsync(p => p
                    .SetProperty(x => x.LastError, reason)
                    .SetProperty(x => x.NextAttemptAt, nextAttemptAt)
                    .SetProperty(x => x.UpdatedAt, DateTime.UtcNow));

        // The condition and the change are one statement: the second of two events waits for the row, finds it paid and
        // changes nothing. Paid is never left and the amount never changes, so the read after it cannot be late. A trigger tells the driver (D304)
        public async Task<PaymentConfirmation> ConfirmAsync(Guid rentalId, long amountInCents, string eventId, DateTime confirmedAt)
        {
            var paid = await DbSet
                .Where(p => p.RentalId == rentalId && p.AmountInCents == amountInCents && p.Status != PaymentStatus.Paid)
                .ExecuteUpdateAsync(p => p
                    .SetProperty(x => x.Status, PaymentStatus.Paid)
                    .SetProperty(x => x.EventId, eventId)
                    .SetProperty(x => x.ConfirmedAt, confirmedAt)
                    .SetProperty(x => x.UpdatedAt, DateTime.UtcNow));
            if (paid > 0) return new PaymentConfirmation(ConfirmationOutcome.PaidNow);

            var due = await DbSet.Where(p => p.RentalId == rentalId).Select(p => (long?)p.AmountInCents).SingleOrDefaultAsync();
            return due is null ? new PaymentConfirmation(ConfirmationOutcome.NoPayment)
                : new PaymentConfirmation(due == amountInCents ? ConfirmationOutcome.AlreadyPaid : ConfirmationOutcome.AnotherAmount, due);
        }

        // One statement, so one instant. A charge accepted once is not waiting for the provider, also when a later
        // request for it fails: it waits for its confirmation
        public Task<PaymentLine> ReadLineAsync(CancellationToken cancellationToken = default) =>
            Context.Database
                .SqlQuery<PaymentLine>($"""
                    SELECT count(*) FILTER (WHERE "Status" = 'Waiting' AND "AcceptedAt" IS NULL)::int AS "Waiting",
                           min("CreatedAt") FILTER (WHERE "Status" = 'Waiting' AND "AcceptedAt" IS NULL) AS "OldestCreatedAt",
                           coalesce(max("Attempts") FILTER (WHERE "Status" = 'Waiting' AND "AcceptedAt" IS NULL), 0) AS "MostAttempts",
                           count(*) FILTER (WHERE "Status" = 'Refused')::int AS "Refused",
                           count(*) FILTER (WHERE "Status" = 'Waiting' AND "AcceptedAt" IS NOT NULL)::int AS "Unconfirmed",
                           min("AcceptedAt") FILTER (WHERE "Status" = 'Waiting') AS "OldestAcceptedAt"
                    FROM "Payments"
                    WHERE "Status" IN ('Waiting', 'Refused')
                    """)
                .SingleAsync(cancellationToken);

        private IQueryable<Payment> StillWaiting(ClaimedCharge claim) =>
            DbSet.Where(p => p.RentalId == claim.RentalId && p.Status == PaymentStatus.Waiting);
    }
}
