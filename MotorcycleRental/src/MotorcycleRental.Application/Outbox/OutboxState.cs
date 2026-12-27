using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Application.Outbox
{
    /// <summary>
    /// How late the outbox is: how many events wait, how long the first of the line has waited and how many times it
    /// was tried. The first one holds the others, so its age is the delay of the line. All zero when nothing waits.
    /// </summary>
    public sealed record OutboxState(int Waiting, TimeSpan OldestAge, int OldestAttempts)
    {
        public static OutboxState From(OutboxLine line, TimeProvider clock) =>
            new(line.Waiting, line.OldestOccurredAt is { } occurredAt ? AgeOf(occurredAt, clock) : TimeSpan.Zero, line.OldestAttempts);

        /// <summary>
        /// The time since an event happened, by the clock in UTC, in which <see cref="OutboxMessage.OccurredAt"/> is
        /// written. Never negative: the process that asks may be a little behind the one that wrote.
        /// </summary>
        public static TimeSpan AgeOf(DateTime occurredAt, TimeProvider clock)
        {
            var age = clock.GetUtcNow().UtcDateTime - occurredAt;
            return age > TimeSpan.Zero ? age : TimeSpan.Zero;
        }
    }
}
