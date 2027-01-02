using Microsoft.Extensions.Logging;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Application.LiveUpdates
{
    /// <summary>
    /// What an instance does each second while somebody is connected to it: reads the changes, tells the ones it has not told,
    /// and now and then removes the old ones (ADR 0012). It remembers between rounds, so there is one for the process, and
    /// one round at a time.
    /// </summary>
    public class LiveChangeRound(ILiveChannel channel, LiveUpdatesSettings settings, ILogger<LiveChangeRound> logger)
    {
        private const int RemovedAtOnce = 500;

        private static readonly TimeSpan BetweenRemovals = TimeSpan.FromMinutes(1);

        // What was told and can still be read again, with its time
        private readonly Dictionary<Guid, DateTime> _told = [];
        private DateTime? _lastReadAt;
        private DateTime? _removedAt;

        /// <summary>Forgets the rounds before: nobody is connected, and who connects later reads the state by itself.</summary>
        public void StartAgain()
        {
            _told.Clear();
            _lastReadAt = _removedAt = null;
        }

        /// <summary>One round. A failure of the database is a warning, and the next round starts where this one would have.</summary>
        public async Task RunAsync(IUnitOfWork unitOfWork, CancellationToken stopping)
        {
            LiveChangeReading reading;
            try
            {
                reading = await WithinTheLimitAsync(stop => unitOfWork.LiveChanges.ReadAsync(_lastReadAt, settings.LookBack, settings.RoundTimeout, stop), stopping);
            }
            catch (Exception ex) when (!stopping.IsCancellationRequested)
            {
                logger.LogWarning(ex, "The changes for the open screens could not be read; the next round reads them");
                return;
            }

            foreach (var change in reading.Changes)
            {
                // Not awaited: one screen that stopped reading would hold the others and the next round
                if (_told.TryAdd(change.Id, change.CreatedAt)) _ = TellAsync(change);
            }

            _lastReadAt = reading.ReadAt;
            foreach (var (id, at) in _told)
            {
                if (at < reading.ReadAt - settings.LookBack) _told.Remove(id);
            }

            if (_removedAt is null || reading.ReadAt - _removedAt >= BetweenRemovals)
            {
                await RemoveOldAsync(unitOfWork, reading.ReadAt, stopping);
            }
        }

        private async Task TellAsync(LiveChange change)
        {
            try
            {
                await channel.TellAsync(change);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "The change {Kind} of {RecordId} was not told to every open screen", change.Kind, change.RecordId);
            }
        }

        private async Task RemoveOldAsync(IUnitOfWork unitOfWork, DateTime now, CancellationToken stopping)
        {
            _removedAt = now;
            try
            {
                var removed = await WithinTheLimitAsync(stop => unitOfWork.LiveChanges.RemoveOlderAsync(settings.RemoveAfter, RemovedAtOnce, settings.RoundTimeout, stop), stopping);
                // a full part may have left some behind
                if (removed == RemovedAtOnce) _removedAt = null;
            }
            catch (Exception ex) when (!stopping.IsCancellationRequested)
            {
                logger.LogWarning(ex, "The old changes could not be removed; it is tried again in a minute");
            }
        }

        private async Task<T> WithinTheLimitAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken stopping)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stopping);
            limit.CancelAfter(settings.RoundTimeout);
            return await work(limit.Token);
        }
    }
}
