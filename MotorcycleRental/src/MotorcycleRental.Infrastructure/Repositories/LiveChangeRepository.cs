using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.Infrastructure.Repositories
{
    public class LiveChangeRepository(AppDbContext context) : BaseRepository<LiveChange>(context), ILiveChangeRepository
    {
        // One statement: the time, and beside it each change, or nothing. So the time comes also when there is no change
        public async Task<LiveChangeReading> ReadAsync(DateTime? lastReadAt, TimeSpan lookBack, CancellationToken cancellationToken = default)
        {
            var since = lastReadAt - lookBack;
            var secondsBack = -lookBack.TotalSeconds;
            var rows = await Context.Database.SqlQuery<DateTime>($"SELECT now() AS \"Value\"")
                .SelectMany(
                    now => DbSet.Where(c => c.CreatedAt >= (since ?? now.AddSeconds(secondsBack))).DefaultIfEmpty(),
                    (now, change) => new { Now = now, Change = change })
                .OrderBy(row => row.Change!.CreatedAt)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            return new LiveChangeReading(rows[0].Now, [.. rows.Select(row => row.Change).OfType<LiveChange>()]);
        }

        // As the removal of the sent events (OutboxRepository), by the clock that wrote the rows
        public Task<int> RemoveOlderAsync(TimeSpan age, int max, CancellationToken cancellationToken = default) =>
            Context.Database.ExecuteSqlAsync($"""
                DELETE FROM "LiveChanges" WHERE "Id" = ANY(ARRAY(
                    SELECT "Id" FROM "LiveChanges" WHERE "CreatedAt" <= now() - {age}
                    ORDER BY "CreatedAt" LIMIT {max} FOR UPDATE SKIP LOCKED))
                """, cancellationToken);
    }
}
