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

        public static async Task<IResult> AnswerAsync(OutboxStateReader outbox, ILoggerFactory loggers, CancellationToken cancellationToken)
        {
            OutboxState state;
            try
            {
                state = await outbox.ReadAsync(cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                loggers.CreateLogger(typeof(OutboxStateEndpoint)).LogError(ex, "The state of the outbox could not be read");

                // the status and the word of /health/ready when the database does not answer
                return Results.Text("Unhealthy", "text/plain", statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            // whole seconds, rounded down: the age is never negative
            return Results.Ok(new Answer(state.Waiting, (long)state.OldestAge.TotalSeconds, state.OldestAttempts));
        }

        private sealed record Answer(int Waiting, long OldestAgeSeconds, int OldestAttempts);
    }
}
