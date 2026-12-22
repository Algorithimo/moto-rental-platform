using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.Infrastructure.Repositories
{
    public class MotorcycleEventRepository : BaseRepository<MotorcycleEvent>, IMotorcycleEventRepository
    {
        public MotorcycleEventRepository(AppDbContext context) : base(context)
        {
        }

        public async Task<IEnumerable<MotorcycleEvent>> GetByYearAsync(int year)
        {
            return await DbSet
                .Where(e => e.Year == year)
                .OrderByDescending(e => e.CreatedAt)
                .ToListAsync();
        }

        public async Task<IEnumerable<MotorcycleEvent>> GetUnprocessedEventsAsync()
        {
            return await DbSet
                .Where(e => e.ProcessedAt == null)
                .OrderBy(e => e.CreatedAt)
                .ToListAsync();
        }

        public async Task<bool> ExistsBySourceEventIdAsync(Guid sourceEventId)
        {
            return await DbSet.AnyAsync(e => e.SourceEventId == sourceEventId);
        }

        public async Task<(IReadOnlyList<MotorcycleEvent> Items, int Total)> GetPageNewestFirstAsync(int page, int pageSize)
        {
            var total = await DbSet.CountAsync();

            // A page past the end, or so far that its offset does not fit an int, holds nothing
            var skip = (long)(page - 1) * pageSize;
            if (skip >= total)
            {
                return (Array.Empty<MotorcycleEvent>(), total);
            }

            var items = await DbSet
                .AsNoTracking()
                .OrderByDescending(e => e.CreatedAt)
                .ThenByDescending(e => e.Id)
                .Skip((int)skip)
                .Take(pageSize)
                .ToListAsync();

            return (items, total);
        }
    }
}