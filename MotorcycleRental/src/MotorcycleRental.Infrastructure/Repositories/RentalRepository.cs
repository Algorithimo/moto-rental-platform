using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.Infrastructure.Repositories
{
    public class RentalRepository : BaseRepository<Rental>, IRentalRepository
    {
        /// <summary>
        /// The limit of the waits travels with the read, so it costs no trip to the database (#192). It counts for what
        /// this connection does next, the save, and the pool clears it when the connection goes back.
        /// </summary>
        private const string MotorcycleAndLimit = $$"""
            SELECT * FROM "Motorcycles"
            WHERE "Id" = {0} AND set_config('lock_timeout', '{{LockWait.Limit}}', false) IS NOT NULL
            """;

        public RentalRepository(AppDbContext context) : base(context)
        {
        }

        public async Task<(IReadOnlyList<Rental> Items, int Total)> GetPageByDriverAsync(Guid driverId, int page, int pageSize)
        {
            return await DbSet
                .Where(r => r.DriverId == driverId)
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .ToPageAsync(page, pageSize);
        }

        public async Task<IEnumerable<Rental>> GetByMotorcycleIdAsync(Guid motorcycleId)
        {
            return await DbSet
                .Include(r => r.Driver)
                .Where(r => r.MotorcycleId == motorcycleId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<Rental?> GetActiveRentalByDriverIdAsync(Guid driverId)
        {
            return await DbSet
                .Include(r => r.Motorcycle)
                .FirstOrDefaultAsync(r => r.DriverId == driverId && r.Status == RentalStatus.Active);
        }

        public async Task<Rental?> GetActiveRentalByMotorcycleIdAsync(Guid motorcycleId)
        {
            return await DbSet
                .Include(r => r.Driver)
                .FirstOrDefaultAsync(r => r.MotorcycleId == motorcycleId && r.Status == RentalStatus.Active);
        }

        public async Task<IEnumerable<Rental>> GetByStatusAsync(RentalStatus status)
        {
            return await DbSet
                .Include(r => r.Motorcycle)
                .Include(r => r.Driver)
                .Where(r => r.Status == status)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<bool> HasActiveRentalAsync(Guid motorcycleId)
        {
            return await DbSet
                .AnyAsync(r => r.MotorcycleId == motorcycleId && r.Status == RentalStatus.Active);
        }

        public async Task<T> WithPartiesAsync<T>(Guid driverId, Guid motorcycleId, Func<Driver?, Motorcycle?, Task<T>> work)
        {
            // One connection from the read to the save, or the limit would stay in another one
            await Context.Database.OpenConnectionAsync();
            try
            {
                var motorcycles = Context.Motorcycles
                    .FromSqlRaw(MotorcycleAndLimit, motorcycleId)
                    .Include(m => m.Rentals.Where(r => r.Status == RentalStatus.Active));

                // One statement, because each trip to the database is time of the client (#192). Only the active rental,
                // that an index keeps to one: with all of them this would return each of one side with each of the other.
                var parties = await Context.Drivers
                    .Include(d => d.Rentals.Where(r => r.Status == RentalStatus.Active))
                    .Where(d => d.Id == driverId)
                    .SelectMany(d => motorcycles.DefaultIfEmpty(), (driver, motorcycle) => new { driver, motorcycle })
                    .AsSingleQuery()
                    .FirstOrDefaultAsync();

                return await work(parties?.driver, parties?.motorcycle);
            }
            finally
            {
                await Context.Database.CloseConnectionAsync();
            }
        }

        public override async Task<Rental?> GetByIdAsync(Guid id)
        {
            return await DbSet
                .Include(r => r.Motorcycle)
                .Include(r => r.Driver)
                .FirstOrDefaultAsync(r => r.Id == id);
        }
    }
}