using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Application.Outbox
{
    /// <summary>How late the outbox is.</summary>
    public sealed record OutboxState(int Waiting, TimeSpan OldestAge, int OldestAttempts)
    {
        public static OutboxState From(OutboxLine line, TimeProvider clock) => new(0, TimeSpan.Zero, 0);
    }
}
