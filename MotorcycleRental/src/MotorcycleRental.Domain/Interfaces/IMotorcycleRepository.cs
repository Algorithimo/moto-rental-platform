using MotorcycleRental.Domain.Entities;

namespace MotorcycleRental.Domain.Interfaces
{
    /// <remarks>A motorcycle read by id comes with none of its rentals (#255).</remarks>
    public interface IMotorcycleRepository : IBaseRepository<Motorcycle>
    {
        Task<Motorcycle?> GetByPlateAsync(string plate);
        Task<bool> ExistsByPlateAsync(string plate);
        /// <summary>A page of the motorcycles whose plate has the filter (all without one), by plate, and how many they are.</summary>
        Task<(IReadOnlyList<Motorcycle> Items, int Total)> GetPageByPlateAsync(string? plateFilter, int page, int pageSize);
        Task<bool> HasRentalsAsync(Guid motorcycleId);
        /// <summary>A page of the motorcycles with no active rental, by model and then plate, and how many they are.</summary>
        Task<(IReadOnlyList<Motorcycle> Items, int Total)> GetPageAvailableAsync(int page, int pageSize);

        /// <summary>
        /// Reads a motorcycle with its active rental only, for an operation that depends on it, and hands it (or null) to
        /// <paramref name="work"/>. From before the read until the work ends nobody else locks the motorcycle, changes it,
        /// deletes it or rents it: they wait, and then read what this one stored. What the work commits is stored
        /// together when it ends, and nothing of it when it throws. A wait that takes too long is a
        /// <see cref="Exceptions.ConcurrencyConflictException"/>. Nothing of this motorcycle may have been read before.
        /// </summary>
        Task<T> WithLockedAsync<T>(Guid id, Func<Motorcycle?, Task<T>> work);

        /// <summary>
        /// The same as <see cref="WithLockedAsync"/> for the removal: the motorcycle comes with none of its rentals, and
        /// <paramref name="work"/> is also told whether any rental of it exists, finished ones included.
        /// </summary>
        Task<T> WithLockedForRemovalAsync<T>(Guid id, Func<Motorcycle?, bool, Task<T>> work);
    }
}