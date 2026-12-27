using MotorcycleRental.Application.Outbox;

namespace MotorcycleRental.Api.Health
{
    /// <summary>
    /// Tells how late the outbox is. It is not a health check: the API serves while nothing sends, so a late outbox
    /// does not make it less ready. Only numbers are answered, nothing of an event.
    /// </summary>
    public static class OutboxStateEndpoint
    {
        public const string Path = "/health/outbox";

        public static async Task<IResult> AnswerAsync(OutboxStateReader outbox, CancellationToken cancellationToken)
        {
            var state = await outbox.ReadAsync(cancellationToken);

            // whole seconds, rounded down: the age is never negative
            return Results.Ok(new Answer(state.Waiting, (long)state.OldestAge.TotalSeconds, state.OldestAttempts));
        }

        private sealed record Answer(int Waiting, long OldestAgeSeconds, int OldestAttempts);
    }
}
