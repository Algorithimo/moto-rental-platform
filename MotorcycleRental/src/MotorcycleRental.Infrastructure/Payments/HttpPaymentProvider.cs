using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Payments;

namespace MotorcycleRental.Infrastructure.Payments
{
    /// <summary>
    /// The provider of ADR 0012, over HTTP. The secret goes to the configured address and to no other: no redirect is
    /// followed and no proxy is used. Only the status is read: the detail of an answer is never what the provider wrote.
    /// </summary>
    public sealed class HttpPaymentProvider : IPaymentProvider, IDisposable
    {
        private readonly HttpClient _client;
        private readonly string _charges;

        public HttpPaymentProvider(PaymentSettings settings)
        {
            _charges = $"{settings.Url!.AbsoluteUri.TrimEnd('/')}/charges/";
            _client = new HttpClient(new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false,
                // One client lives as long as the worker: a connection kept for ever would not see a new address of the name
                PooledConnectionLifetime = TimeSpan.FromMinutes(2)
            })
            {
                Timeout = settings.AttemptTimeout
            };
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.Secret);
        }

        public async Task<ChargeAnswer> AskAsync(Guid rentalId, long amountInCents, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, _charges + rentalId)
            {
                Content = JsonContent.Create(new { amountInCents, currency = "BRL" })
            };

            try
            {
                // The headers are enough: a body that never ends holds nothing
                using var answer = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var status = (int)answer.StatusCode;
                return new ChargeAnswer(OutcomeOf(status), $"answered {status}");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return Failed(string.Create(CultureInfo.InvariantCulture, $"no answer in {_client.Timeout.TotalSeconds} s"));
            }
            catch (HttpRequestException ex)
            {
                return Failed(ex.InnerException is SocketException socket
                    ? $"no connection ({socket.SocketErrorCode})"
                    : $"no answer ({ex.HttpRequestError})");
            }
        }

        private static ChargeAnswer Failed(string detail) => new(ChargeOutcome.Failed, detail);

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
