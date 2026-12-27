using System.Collections.Concurrent;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Domain.Events;
using Npgsql;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>Stands around the real handler of an event: tells how it was called, and can hold what it is asked.</summary>
internal sealed class HandlerProbe
{
    private readonly ConcurrentQueue<Guid> _failures = new();
    private readonly object _counting = new();
    private volatile TaskCompletionSource? _held;
    private int _calls;
    private int _now;
    private int _mostAtOnce;
    private int _losing;

    /// <summary>How many events are being handled at this moment.</summary>
    public int Now => Volatile.Read(ref _now);

    public int Calls => Volatile.Read(ref _calls);

    /// <summary>The largest number of events that were being handled at the same moment.</summary>
    public int MostAtOnce => Volatile.Read(ref _mostAtOnce);

    /// <summary>How many times the handling of this event failed.</summary>
    public int FailuresOf(MotorcycleCreatedEvent motorcycleCreated) => _failures.Count(id => id == motorcycleCreated.Id);

    /// <summary>From now on every call waits, before the real handler, until <see cref="Release"/>.</summary>
    public void Hold() => _held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Release()
    {
        var held = _held;
        _held = null;
        held?.SetResult();
    }

    /// <summary>The next call does its work and then fails, as a connection that dropped before the answer.</summary>
    public void LoseTheNextAnswer() => Volatile.Write(ref _losing, 1);

    public IMotorcycleCreatedHandler Around(IMotorcycleCreatedHandler real) => new Probed(this, real);

    private void Count(int change)
    {
        lock (_counting)
        {
            _now += change;
            if (change > 0) _calls++;
            _mostAtOnce = Math.Max(_mostAtOnce, _now);
        }
    }

    private sealed class Probed(HandlerProbe probe, IMotorcycleCreatedHandler real) : IMotorcycleCreatedHandler
    {
        public async Task<NotificationOutcome> HandleAsync(MotorcycleCreatedEvent motorcycleCreated)
        {
            probe.Count(+1);
            try
            {
                if (probe._held is { } held) await held.Task;
                var outcome = await real.HandleAsync(motorcycleCreated);
                if (Interlocked.Exchange(ref probe._losing, 0) == 1)
                {
                    throw new NpgsqlException("The connection was dropped", new TimeoutException("No answer in time"));
                }
                return outcome;
            }
            catch
            {
                probe._failures.Enqueue(motorcycleCreated.Id);
                throw;
            }
            finally
            {
                probe.Count(-1);
            }
        }
    }
}
