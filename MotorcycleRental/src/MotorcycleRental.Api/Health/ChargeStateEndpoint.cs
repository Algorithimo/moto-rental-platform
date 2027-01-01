using MotorcycleRental.Application.Payments;

namespace MotorcycleRental.Api.Health
{
    /// <summary>
    /// Tells how the charges of the returned rentals are. As the state of the outbox, it is not a health check: a
    /// provider that is down does not make the API less ready. Only numbers are answered, nothing of a rental.
    /// </summary>
    public static class ChargeStateEndpoint
    {
        public const string Path = "/health/charges";

        public static async Task<IResult> AnswerAsync(PaymentStateReader payments, ILoggerFactory loggers, CancellationToken cancellationToken)
        {
            PaymentState state;
            try
            {
                state = await payments.ReadAsync(cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                loggers.CreateLogger(typeof(ChargeStateEndpoint)).LogError(ex, "The state of the charges could not be read");

                // the status and the word of /health/ready when the database does not answer
                return Results.Text("Unhealthy", "text/plain", statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            return Results.Ok(new Answer(state.Waiting, (long)state.OldestAge.TotalSeconds, state.MostAttempts, state.Refused,
                state.Unconfirmed, (long)state.OldestUnconfirmedAge.TotalSeconds));
        }

        private sealed record Answer(int Waiting, long OldestAgeSeconds, int MostAttempts, int Refused, int Unconfirmed, long OldestUnconfirmedAgeSeconds);
    }
}
