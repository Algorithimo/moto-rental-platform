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
