using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Domain.Interfaces
{
    public interface IRentalRepository : IBaseRepository<Rental>
    {
        Task<IEnumerable<Rental>> GetByDriverIdAsync(Guid driverId);
        Task<IEnumerable<Rental>> GetByMotorcycleIdAsync(Guid motorcycleId);
        Task<Rental?> GetActiveRentalByDriverIdAsync(Guid driverId);
        Task<Rental?> GetActiveRentalByMotorcycleIdAsync(Guid motorcycleId);
        Task<IEnumerable<Rental>> GetByStatusAsync(RentalStatus status);
        Task<bool> HasActiveRentalAsync(Guid motorcycleId);

        /// <summary>
        /// Reads the driver and the motorcycle of a new rental together, each with its active rental and none of the past
        /// ones, and hands them (or null) to <paramref name="work"/>. It takes no lock: a change made meanwhile by another request is found by the database when the rental is saved
        /// (ADR 0006 and 0011). A save of the work that waits too long for another request is a
        /// <see cref="Exceptions.ConcurrencyConflictException"/>.
        /// </summary>
        Task<T> WithPartiesAsync<T>(Guid driverId, Guid motorcycleId, Func<Driver?, Motorcycle?, Task<T>> work);
    }
}