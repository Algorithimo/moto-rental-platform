using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Domain.Interfaces
{
    /// <summary>The changes the screens are told of. The triggers of the database add them; here they are read and removed.</summary>
    public interface ILiveChangeRepository : IBaseRepository<LiveChange>
    {
        /// <summary>
        /// The changes since <paramref name="lookBack"/> before the last reading, or before now when there was none, the oldest
        /// first. Every time is of the clock of the database. It is given up after <paramref name="limit"/>.
        /// </summary>
        Task<LiveChangeReading> ReadAsync(DateTime? lastReadAt, TimeSpan lookBack, TimeSpan limit, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes at most <paramref name="max"/> changes older than <paramref name="age"/>, and answers how many. It waits for
        /// nobody: what another instance is removing is left to it.
        /// </summary>
        Task<int> RemoveOlderAsync(TimeSpan age, int max, TimeSpan limit, CancellationToken cancellationToken = default);
    }
}
