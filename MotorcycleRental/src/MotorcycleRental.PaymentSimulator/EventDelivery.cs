using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace MotorcycleRental.PaymentSimulator
{
    /// <summary>Tells the receiver that a charge was paid, as docs/adr/0012-payment-events-and-live-updates.md (D208) says.</summary>
    public sealed class EventDelivery(SimulatorSettings settings, HttpMessageHandler network, TimeProvider clock, ILogger<EventDelivery> log)
    {
        private readonly HttpClient _client = new(network) { Timeout = settings.Timeout };

        /// <summary>Confirms the charge, when it was not confirmed yet, and sends its event.</summary>
        public async Task DeliverAsync(Charge charge, CancellationToken stopping)
        {
            await Task.Delay(settings.ConfirmAfter, clock, stopping);
            var body = BodyOf(charge);
            await AttemptAsync(charge, body, stopping);
        }

        // The time of the fact, in whole seconds as the record writes it; the time of an attempt is in its header.
        private byte[] BodyOf(Charge charge) => JsonSerializer.SerializeToUtf8Bytes(new
        {
            type = "payment.confirmed",
            timestamp = clock.GetUtcNow().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            data = new { rentalId = charge.RentalId, amountInCents = charge.AmountInCents, currency = "BRL", simulated = true }
        });

        private async Task AttemptAsync(Charge charge, byte[] body, CancellationToken stopping)
        {
            var time = clock.GetUtcNow().ToUnixTimeSeconds();
            using var request = new HttpRequestMessage(HttpMethod.Post, settings.WebhookUrl) { Content = new ByteArrayContent(body) };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            request.Headers.Add("webhook-id", charge.EventId);
            request.Headers.Add("webhook-timestamp", time.ToString(CultureInfo.InvariantCulture));
            request.Headers.Add("webhook-signature", settings.Signature.Sign(charge.EventId, time, body));

            using var answer = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stopping);
        }
    }
}
