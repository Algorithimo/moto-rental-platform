using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Domain.Interfaces
{
    public interface IOutboxRepository : IBaseRepository<OutboxMessage>
    {
        /// <summary>
        /// Hands the events waiting to be sent, oldest first and at most <paramref name="max"/>, to
        /// <paramref name="work"/>, and then stores what it changed in them. One caller works at a time: while another
        /// one does, this returns false and <paramref name="work"/> is not called. When the caller dies or the storing
        /// fails, the events are waiting again.
        /// </summary>
        Task<bool> WithPendingAsync(int max, Func<IReadOnlyList<OutboxMessage>, Task> work);

        /// <summary>
        /// How many events wait, and the first of the line. It takes no lock and does not wait for whoever is sending:
        /// what the sender has not stored yet is not seen.
        /// </summary>
        Task<OutboxLine> ReadLineAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes at most <paramref name="max"/> events sent at <paramref name="sentUntil"/> or before, the oldest
        /// first, and answers how many. An event that waits is never removed.
        /// </summary>
        Task<int> RemoveSentAsync(DateTime sentUntil, int max, CancellationToken cancellationToken = default);
    }
}
