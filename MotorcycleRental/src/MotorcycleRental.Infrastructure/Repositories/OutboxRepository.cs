using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.Infrastructure.Repositories
{
    public class OutboxRepository : BaseRepository<OutboxMessage>, IOutboxRepository
    {
        /// <summary>
        /// The number of the lock that says somebody is sending the events (any number, used for nothing else in this
        /// database). It belongs to the transaction: the database releases it at the end, also when the holder dies.
        /// </summary>
        public const long SendingLock = 5_600_056;

        public OutboxRepository(AppDbContext context) : base(context)
        {
        }

        public async Task<OutboxLine> ReadLineAsync(CancellationToken cancellationToken = default)
        {
            // One statement, so one instant: the first of the line, and the count of all that waits, which the window
            // takes before LIMIT. Both conditions are the ones of the partial index of the waiting events. No row
            // lock is asked, so it does not wait for the dispatcher.
            var first = await Context.Database
                .SqlQuery<FirstOfTheLine>($"""
                    SELECT count(*) OVER ()::int AS "Waiting", "OccurredAt", "Attempts"
                    FROM "OutboxMessages"
                    WHERE "SentAt" IS NULL
                    ORDER BY "Position"
                    LIMIT 1
                    """)
                .ToListAsync(cancellationToken);

            return first is [var row] ? new OutboxLine(row.Waiting, row.OccurredAt, row.Attempts) : OutboxLine.Empty;
        }

        private sealed record FirstOfTheLine(int Waiting, DateTime OccurredAt, int Attempts);

        // One statement with no transaction around it, and without the lock of the dispatcher. An event that waits has no
        // SentAt, so it never meets the condition.
        public Task<int> RemoveSentAsync(DateTime sentUntil, int max, CancellationToken cancellationToken = default) =>
            Context.Database.ExecuteSqlAsync($"""
                DELETE FROM "OutboxMessages" WHERE "Id" = ANY(ARRAY(
                    SELECT "Id" FROM "OutboxMessages" WHERE "SentAt" <= {sentUntil}
                    ORDER BY "SentAt" LIMIT {max} FOR UPDATE SKIP LOCKED))
                """, cancellationToken);

        public async Task<bool> WithPendingAsync(int max, Func<IReadOnlyList<OutboxMessage>, Task> work)
        {
            await using var transaction = await Context.Database.BeginTransactionAsync();

            // One sender at a time, and not SKIP LOCKED: a second sender would take the events after the ones the
            // first is still sending, and the order would be lost.
            var alone = await Context.Database
                .SqlQuery<bool>($"SELECT pg_try_advisory_xact_lock({SendingLock}) AS \"Value\"")
                .SingleAsync();
            if (!alone)
            {
                return false;
            }

            var pending = await DbSet
                .Where(m => m.SentAt == null)
                .OrderBy(m => m.Position)
                .Take(max)
                .ToListAsync();

            await work(pending);

            await Context.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        }
    }
}
