namespace MotorcycleRental.Domain.Events
{
    /// <summary>
    /// What the outbox holds at one instant: how many events wait and, of the first one in the order of the line,
    /// when it happened and how many times it was tried. With nothing waiting, no time and no attempts.
    /// </summary>
    public sealed record OutboxLine(int Waiting, DateTime? OldestOccurredAt, int OldestAttempts)
    {
        public static readonly OutboxLine Empty = new(0, null, 0);
    }
}
