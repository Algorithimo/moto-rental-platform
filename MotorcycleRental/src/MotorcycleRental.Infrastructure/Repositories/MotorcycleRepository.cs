using System.Data;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;
using Npgsql;

namespace MotorcycleRental.Infrastructure.Repositories
{
    public class MotorcycleRepository : BaseRepository<Motorcycle>, IMotorcycleRepository
    {
        /// <summary>
        /// FOR UPDATE, and not the weaker FOR NO KEY UPDATE: it also stops the lock that the foreign key takes when a
        /// rental is inserted, so a rental written by code that does not come through here waits too (ADR 0011). The
        /// limit counts for each wait of the transaction, and ends with it.
        /// </summary>
        private const string LockTheRow = $$"""
            SET LOCAL lock_timeout = '{{LockWait.Limit}}';
            SELECT "Id" FROM "Motorcycles" WHERE "Id" = {0} FOR UPDATE
            """;

        public MotorcycleRepository(AppDbContext context) : base(context)
        {
        }

        public async Task<Motorcycle?> GetByPlateAsync(string plate)
        {
            return await DbSet
                .FirstOrDefaultAsync(m => m.Plate.Value == plate.ToUpper());
        }

        public async Task<bool> ExistsByPlateAsync(string plate)
        {
            return await DbSet
                .AnyAsync(m => m.Plate.Value == plate.ToUpper());
        }

        public async Task<(IReadOnlyList<Motorcycle> Items, int Total)> GetPageByPlateAsync(string? plateFilter, int page, int pageSize)
        {
            var query = DbSet.AsQueryable();

            if (!string.IsNullOrWhiteSpace(plateFilter))
            {
                var upperFilter = plateFilter.ToUpper();
                query = query.Where(m => m.Plate.Value.Contains(upperFilter));
            }

            return await query.OrderBy(m => m.Plate.Value).ToPageAsync(page, pageSize);
        }

        public async Task<bool> HasRentalsAsync(Guid motorcycleId)
        {
            return await Context.Rentals
                .AnyAsync(r => r.MotorcycleId == motorcycleId);
        }

        public async Task<(IReadOnlyList<Motorcycle> Items, int Total)> GetPageAvailableAsync(int page, int pageSize)
        {
            // The active rentals are asked inside each statement, so their ids are never read into memory
            return await DbSet
                .Where(m => !Context.Rentals.Any(r => r.MotorcycleId == m.Id && r.Status == Domain.Enums.RentalStatus.Active))
                .OrderBy(m => m.Model)
                .ThenBy(m => m.Plate.Value)
                .ToPageAsync(page, pageSize);
        }

        public override async Task<Motorcycle?> GetByIdAsync(Guid id)
        {
            return await DbSet
                .Include(m => m.Rentals)
                .FirstOrDefaultAsync(m => m.Id == id);
        }

        public Task<T> WithLockedAsync<T>(Guid id, Func<Motorcycle?, Task<T>> work) => LockedAsync(id, async () => await work(
            await DbSet
                .Include(m => m.Rentals.Where(r => r.Status == Domain.Enums.RentalStatus.Active))
                .FirstOrDefaultAsync(m => m.Id == id)));

        public Task<T> WithLockedForRemovalAsync<T>(Guid id, Func<Motorcycle?, bool, Task<T>> work) => LockedAsync(id, async () =>
        {
            // One statement, because a trip made with the lock held is time that the others wait
            var found = await DbSet
                .Where(m => m.Id == id)
                .Select(m => new { Motorcycle = m, HasRentals = Context.Rentals.Any(r => r.MotorcycleId == m.Id) })
                .FirstOrDefaultAsync();
            return await work(found?.Motorcycle, found?.HasRentals ?? false);
        });

        private async Task<T> LockedAsync<T>(Guid id, Func<Task<T>> readAndWork)
        {
            await using var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

            try
            {
                await Context.Database.ExecuteSqlRawAsync(LockTheRow, id);
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.LockNotAvailable)
            {
                throw new ConcurrencyConflictException("Another request held the motorcycle for too long");
            }

            // A statement of its own, after the lock: each one sees what was committed when it began, so rentals read
            // together with the lock would be the ones from before the wait.
            var result = await readAndWork();

            await transaction.CommitAsync();
            return result;
        }
    }
}