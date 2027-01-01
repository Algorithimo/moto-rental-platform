using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace MotorcycleRental.PaymentSimulator
{
    /// <summary>Tells the receiver that a charge was paid, as docs/adr/0012-payment-events-and-live-updates.md (D208) says.</summary>
    public sealed class EventDelivery(
        SimulatorSettings settings, Charges charges, ModeInUse mode, HttpMessageHandler network, TimeProvider clock, ILogger<EventDelivery> log) : IDisposable
    {
        private static readonly TimeSpan LongestHold = TimeSpan.FromMinutes(1);

        private readonly HttpClient _client = new(network) { Timeout = settings.Timeout };
        private readonly Lock _order = new();

        // The event that waits for the one of the next charge, in the mode "outOfOrder"
        private TaskCompletionSource? _held;

        public void Dispose() => _client.Dispose();

        /// <summary>Confirms the charge, when it was not confirmed yet, and sends its event.</summary>
        public async Task DeliverAsync(Charge charge, CancellationToken stopping)
        {
            // Before any wait, so that the order is the one of the requests
            var (hold, toFree) = TakePlace();
            try
            {
                if (charge.Body is null)
                {
                    await Task.Delay(settings.ConfirmAfter, clock, stopping);
                    charge.Body = BodyOf(charge);
                }

                if (hold is not null) await WaitForAnotherAsync(charge, hold, stopping);

                var attempt = 1;
                for (; await AttemptAsync(charge, charge.Body, attempt, stopping) is { } asked; attempt++)
                {
                    toFree?.TrySetResult();
                    if (attempt == settings.Attempts)
                    {
                        log.LogWarning("The event {EventId} of the rental {RentalId} was not acknowledged in {Attempts} attempts: it is not sent again until its charge is asked for again",
                            charge.EventId, charge.RentalId, attempt);
                        return;
                    }

                    await Task.Delay(WaitAfter(attempt, asked), clock, stopping);
                }

                // The second copy is not repeated when it fails
                if (mode.Current == DeliveryMode.Twice) await AttemptAsync(charge, charge.Body, attempt + 1, stopping);
            }
            catch (Exception) when (stopping.IsCancellationRequested)
            {
                // The event is lost with the charge, and comes back when the platform asks for it again (D218)
            }
            catch (Exception unexpected)
            {
                log.LogError(unexpected, "The event {EventId} of the rental {RentalId} was not sent, and is not sent again until its charge is asked for again",
                    charge.EventId, charge.RentalId);
            }
            finally
            {
                toFree?.TrySetResult();
                LeavePlace(hold);
                charges.WayEnded(charge);
            }
        }

        /// <summary>An event is held, or frees the one that is held by going first; most do neither.</summary>
        private (TaskCompletionSource? Hold, TaskCompletionSource? ToFree) TakePlace()
        {
            lock (_order)
            {
                var toFree = _held;
                _held = toFree is null && mode.Current == DeliveryMode.OutOfOrder
                    ? new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
                    : null;
                return (_held, toFree);
            }
        }

        private void LeavePlace(TaskCompletionSource? hold)
        {
            lock (_order) if (_held == hold) _held = null;
        }

        private async Task WaitForAnotherAsync(Charge charge, TaskCompletionSource hold, CancellationToken stopping)
        {
            try
            {
                await hold.Task.WaitAsync(LongestHold, clock, stopping);
            }
            catch (TimeoutException)
            {
                // Now, and not when its attempts end: the next charge is held in its turn
                LeavePlace(hold);
                log.LogWarning("The event {EventId} of the rental {RentalId} was held to go out of order, and no other came: it goes alone",
                    charge.EventId, charge.RentalId);
            }
        }

        // Doubles each time. What the receiver asks for makes it longer and never shorter.
        private TimeSpan WaitAfter(int attempt, TimeSpan asked) => TimeSpan.FromSeconds(Math.Min(
            Math.Max(settings.FirstRetry.TotalSeconds * Math.Pow(2, attempt - 1), asked.TotalSeconds),
            SimulatorSettings.LongestWait.TotalSeconds));

        // The time of the fact, in whole seconds as the record writes it; the time of an attempt is in its header.
        private byte[] BodyOf(Charge charge) => JsonSerializer.SerializeToUtf8Bytes(new
        {
            type = "payment.confirmed",
            timestamp = clock.GetUtcNow().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            data = new { rentalId = charge.RentalId, amountInCents = charge.AmountInCents, currency = "BRL", simulated = true }
        });

        /// <summary>
        /// Sends the event once. Null when the receiver acknowledged it, which only a 2xx does; otherwise the wait it
        /// asked for in "Retry-After", or zero.
        /// </summary>
        private async Task<TimeSpan?> AttemptAsync(Charge charge, byte[] body, int attempt, CancellationToken stopping)
        {
            // Read at each attempt: a delivery that is being refused becomes good when the mode goes back to normal
            var inUse = mode.Current;
            var time = (clock.GetUtcNow() - (inUse == DeliveryMode.OldEvent ? TimeSpan.FromHours(1) : TimeSpan.Zero)).ToUnixTimeSeconds();
            var signature = inUse == DeliveryMode.InvalidSignature ? new WebhookSignature(RandomNumberGenerator.GetBytes(24)) : settings.Signature;

            using var request = new HttpRequestMessage(HttpMethod.Post, settings.WebhookUrl) { Content = new ByteArrayContent(body) };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            request.Headers.Add("webhook-id", charge.EventId);
            request.Headers.Add("webhook-timestamp", time.ToString(CultureInfo.InvariantCulture));
            request.Headers.Add("webhook-signature", signature.Sign(charge.EventId, time, body));

            HttpResponseMessage? answer = null;
            try
            {
                answer = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stopping);
            }
            catch (Exception lost) when (lost is HttpRequestException || (lost is OperationCanceledException && !stopping.IsCancellationRequested))
            {
                // Nobody listens, the connection was lost, or the time is over: no answer
            }

            using (answer)
            {
                log.LogInformation("Event {EventId} of the rental {RentalId}, attempt {Attempt}: {Answer}",
                    charge.EventId, charge.RentalId, attempt, answer is null ? "no answer" : (int)answer.StatusCode);
                if (answer is { IsSuccessStatusCode: true }) return null;

                var retryAfter = answer?.Headers.RetryAfter;
                return retryAfter?.Delta ?? retryAfter?.Date - clock.GetUtcNow() ?? TimeSpan.Zero;
            }
        }
    }
}
