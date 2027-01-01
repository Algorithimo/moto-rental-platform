using System.Globalization;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Domain.Events;
using Npgsql;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>Stands around the real handler of an event: tells how it was called, and can hold what it is asked.</summary>
internal sealed class HandlerProbe
{
    private readonly List<Attempt> _attempts = [];
    private readonly object _counting = new();
    private volatile TaskCompletionSource? _held;
    private int _now;
    private int _mostAtOnce;
    private int _losing;

    /// <summary>How many events are being handled at this moment.</summary>
    public int Now => Volatile.Read(ref _now);

    public int Calls => Attempts().Length;

    /// <summary>The largest number of events that were being handled at the same moment.</summary>
    public int MostAtOnce => Volatile.Read(ref _mostAtOnce);

    /// <summary>How many times the handling of this event failed.</summary>
    public int FailuresOf(MotorcycleCreatedEvent motorcycleCreated) => Attempts().Count(attempt => attempt.Event == motorcycleCreated.Id && attempt.Error is not null);

    /// <summary>
    /// True when an attempt of this event ended with no error: the handler returned. The consumer acknowledges the delivery
    /// after that, so this says nothing about what the broker has heard.
    /// </summary>
    public bool Handled(MotorcycleCreatedEvent motorcycleCreated) =>
        Attempts().Any(attempt => attempt.Event == motorcycleCreated.Id && attempt is { End: not null, Error: null });

    /// <summary>
    /// The attempts that did not end well, in order, and how many times each event failed. The events are numbered as
    /// they are given. Of an error only the type is told: its message may hold an address.
    /// </summary>
    public string Tell(IReadOnlyList<MotorcycleCreatedEvent> events)
    {
        var attempts = Attempts();
        string Seconds(DateTime moment) => (moment - attempts[0].Start).TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
        return string.Join(Environment.NewLine,
        [
            "Attempts that failed or did not end, in order (seconds since the first attempt):",
            .. attempts.Where(attempt => attempt.End is null || attempt.Error is not null).Select(attempt =>
                $"  event {events.TakeWhile(e => e.Id != attempt.Event).Count() + 1}  {Seconds(attempt.Start)} to "
                + (attempt.End is { } end ? $"{Seconds(end)}  {attempt.Error}" : "now, not ended")),
            "Failures by event: " + string.Join(", ", events.Select((e, index) => $"{index + 1}: {FailuresOf(e)}"))
        ]);
    }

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

    private Attempt[] Attempts()
    {
        lock (_counting) return [.. _attempts];
    }

    /// <summary>Counts an attempt that starts, and gives its place.</summary>
    private int Begin(Guid id)
    {
        lock (_counting)
        {
            _attempts.Add(new Attempt(id, DateTime.UtcNow));
            _mostAtOnce = Math.Max(_mostAtOnce, ++_now);
            return _attempts.Count - 1;
        }
    }

    private void End(int place, Exception? error)
    {
        lock (_counting)
        {
            _attempts[place] = _attempts[place] with { End = DateTime.UtcNow, Error = error?.GetType().Name };
            _now--;
        }
    }

    /// <summary>One call of the handler; the error is the type of what it threw.</summary>
    private sealed record Attempt(Guid Event, DateTime Start, DateTime? End = null, string? Error = null);

    private sealed class Probed(HandlerProbe probe, IMotorcycleCreatedHandler real) : IMotorcycleCreatedHandler
    {
        public async Task<NotificationOutcome> HandleAsync(MotorcycleCreatedEvent motorcycleCreated)
        {
            var place = probe.Begin(motorcycleCreated.Id);
            try
            {
                if (probe._held is { } held) await held.Task;
                var outcome = await real.HandleAsync(motorcycleCreated);
                if (Interlocked.Exchange(ref probe._losing, 0) == 1)
                {
                    throw new NpgsqlException("The connection was dropped", new TimeoutException("No answer in time"));
                }
                probe.End(place, error: null);
                return outcome;
            }
            catch (Exception ex)
            {
                probe.End(place, ex);
                throw;
            }
        }
    }
}
