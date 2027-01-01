using MotorcycleRental.Domain.Entities;

namespace MotorcycleRental.Domain.Interfaces
{
    public interface IRentalRepository : IBaseRepository<Rental>
    {
        /// <summary>A page of the rentals of a driver, newest first, and how many the driver has.</summary>
        Task<(IReadOnlyList<Rental> Items, int Total)> GetPageByDriverAsync(Guid driverId, int page, int pageSize);

        /// <summary>
        /// Reads the driver who is this person and the motorcycle of a new rental together, each with its active rental and none of the past
        /// ones, and hands them (or null) to <paramref name="work"/>. It takes no lock: a change made meanwhile by another request is found by the database when the rental is saved
        /// (ADR 0006 and 0011). A save of the work that waits too long for another request is a
        /// <see cref="Exceptions.ConcurrencyConflictException"/>.
        /// </summary>
        Task<T> WithPartiesAsync<T>(string subject, Guid motorcycleId, Func<Driver?, Motorcycle?, Task<T>> work);
    }
}
