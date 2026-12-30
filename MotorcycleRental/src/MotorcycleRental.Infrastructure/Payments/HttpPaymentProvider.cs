using System.Net.Http.Headers;
using System.Net.Http.Json;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Payments;

namespace MotorcycleRental.Infrastructure.Payments
{
    /// <summary>The provider of ADR 0012, over HTTP.</summary>
    public sealed class HttpPaymentProvider : IPaymentProvider, IDisposable
    {
        private readonly HttpClient _client;
        private readonly string _charges;

        public HttpPaymentProvider(PaymentSettings settings)
        {
            _charges = $"{settings.Url!.AbsoluteUri.TrimEnd('/')}/charges/";
            _client = new HttpClient();
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.Secret);
        }

        public async Task<ChargeAnswer> AskAsync(Guid rentalId, long amountInCents, CancellationToken cancellationToken)
        {
            using var answer = await _client.PutAsJsonAsync(_charges + rentalId, new { amountInCents, currency = "BRL" }, cancellationToken);
            var status = (int)answer.StatusCode;
            return new ChargeAnswer(OutcomeOf(status), $"answered {status}");
        }

        private static ChargeOutcome OutcomeOf(int status) => status switch
        {
            200 or 201 => ChargeOutcome.Accepted,
            422 => ChargeOutcome.RefusedForGood,
            >= 400 and < 500 => ChargeOutcome.RequestRefused,
            _ => ChargeOutcome.Failed
        };

        public void Dispose() => _client.Dispose();
    }
}
