using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MotorcycleRental.PaymentSimulator
{
    /// <summary>What the simulator answers. Everything it answers says that it is a simulator.</summary>
    public sealed record Answer(int Status, string? Error = null, string? Mode = null, string? Allow = null);

    /// <summary>
    /// A payment provider that moves no money. It is two web servers in one process: one takes the charges, the other
    /// the controls of a test, each with its address and its secret (D217).
    /// </summary>
    public sealed class Simulator : IAsyncDisposable
    {
        private const string ChargesPath = "/charges/";

        private static readonly JsonSerializerOptions Json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private static readonly Dictionary<string, DeliveryMode> Modes = Enum.GetValues<DeliveryMode>().ToDictionary(NameOf);

        private readonly WebApplication _chargesServer;
        private readonly WebApplication _controlsServer;
        private readonly Charges _charges = new();
        private readonly ModeInUse _mode = new();
        private readonly EventDelivery _delivery;

        public Simulator(IConfiguration configuration)
        {
            var settings = SimulatorSettings.Read(configuration);
            _chargesServer = Server(settings.ChargesUrl, settings.ChargesSecret, AnswerChargeAsync);
            _controlsServer = Server(settings.ControlsUrl, settings.ControlsSecret, AnswerControlAsync);
            // A redirect is an answer that did not acknowledge the event
            _delivery = new EventDelivery(settings, _charges, _mode, new SocketsHttpHandler { AllowAutoRedirect = false }, TimeProvider.System,
                _chargesServer.Services.GetRequiredService<ILogger<EventDelivery>>());
        }

        /// <summary>Where the charges are asked for, once it started.</summary>
        public Uri ChargesAddress => new(_chargesServer.Urls.Single());

        /// <summary>Where the controls are, once it started.</summary>
        public Uri ControlsAddress => new(_controlsServer.Urls.Single());

        /// <summary>Runs until the process is told to stop. When one server cannot start, the other stops too.</summary>
        public static async Task RunAsync(IConfiguration configuration)
        {
            await using var simulator = new Simulator(configuration);
            await simulator.StartAsync();
            await Task.WhenAll(simulator._chargesServer.WaitForShutdownAsync(), simulator._controlsServer.WaitForShutdownAsync());
        }

        public async Task StartAsync()
        {
            await _chargesServer.StartAsync();
            await _controlsServer.StartAsync();
        }

        public async ValueTask DisposeAsync()
        {
            // To dispose is not to be told to stop, and an event would go on
            await Task.WhenAll(_chargesServer.StopAsync(), _controlsServer.StopAsync());
            await _chargesServer.DisposeAsync();
            await _controlsServer.DisposeAsync();
            _delivery.Dispose();
        }

        private static WebApplication Server(string url, string secret, Func<HttpRequest, Task<Answer>> route)
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 4096);
            builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);

            var app = builder.Build();
            app.Urls.Add(url);
            app.Run(http => AnswerAsync(http, secret, route, app.Logger));
            return app;
        }

        /// <summary>Asks for the secret before it looks at anything else, and answers in JSON whatever happens.</summary>
        public static async Task AnswerAsync(HttpContext http, string secret, Func<HttpRequest, Task<Answer>> route, ILogger log)
        {
            Answer answer;
            try
            {
                answer = CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(http.Request.Headers.Authorization.ToString()), Encoding.UTF8.GetBytes($"Bearer {secret}"))
                    ? await route(http.Request)
                    : new Answer(StatusCodes.Status401Unauthorized, "The secret of this address is missing or wrong.");
            }
            catch (BadHttpRequestException refused)
            {
                answer = new Answer(refused.StatusCode, "The body of the request could not be read, or is over 4 KB.");
            }
            catch (Exception unexpected)
            {
                log.LogError(unexpected, "A request to the simulator failed");
                answer = new Answer(StatusCodes.Status500InternalServerError, "The simulator failed: look at its log.");
            }

            http.Response.StatusCode = answer.Status;
            if (answer.Status == StatusCodes.Status401Unauthorized) http.Response.Headers.WWWAuthenticate = "Bearer";
            if (answer.Allow is not null) http.Response.Headers.Allow = answer.Allow;
            await http.Response.WriteAsJsonAsync(new { simulated = true, answer.Error, answer.Mode }, Json);
        }

        private async Task<Answer> AnswerChargeAsync(HttpRequest request)
        {
            var path = request.Path.Value ?? "";
            if (!path.StartsWith(ChargesPath, StringComparison.Ordinal) || !Guid.TryParseExact(path.AsSpan(ChargesPath.Length), "D", out var rentalId))
                return NotFound();
            if (!HttpMethods.IsPut(request.Method)) return NotAllowed("PUT");

            if (await ReadAsync<ChargeRequest>(request) is not { AmountInCents: >= 1 and var amount, Currency: "BRL" })
                return new Answer(StatusCodes.Status400BadRequest, "Send amountInCents, a whole number from 1, and currency, which is BRL.");

            var outcome = _charges.Ask(rentalId, amount, refuse: _mode.Current == DeliveryMode.Refuse, out var toSend);
            // Not awaited: the event takes minutes when it is refused, and one that fails does not hold another
            if (toSend is not null) _ = _delivery.DeliverAsync(toSend, _chargesServer.Lifetime.ApplicationStopping);

            return outcome switch
            {
                ChargeOutcome.Created => new Answer(StatusCodes.Status201Created),
                ChargeOutcome.Repeated => new Answer(StatusCodes.Status200OK),
                ChargeOutcome.AnotherAmount => new Answer(StatusCodes.Status409Conflict, "This rental already has a charge of another amount."),
                ChargeOutcome.Refused => new Answer(StatusCodes.Status422UnprocessableEntity, "The charge of this rental is refused for good."),
                _ => throw new InvalidOperationException($"No answer for {outcome}")
            };
        }

        private async Task<Answer> AnswerControlAsync(HttpRequest request)
        {
            if (request.Path != "/mode") return NotFound();
            if (HttpMethods.IsPut(request.Method))
            {
                if ((await ReadAsync<ModeRequest>(request))?.Mode is not { } asked || !Modes.TryGetValue(asked, out var mode))
                    return new Answer(StatusCodes.Status400BadRequest, $"Send mode, which is one of: {string.Join(", ", Modes.Keys)}.");

                _mode.Current = mode;
            }
            else if (!HttpMethods.IsGet(request.Method))
            {
                return NotAllowed("GET, PUT");
            }

            return new Answer(StatusCodes.Status200OK, Mode: NameOf(_mode.Current));
        }

        private static string NameOf(DeliveryMode mode) => JsonNamingPolicy.CamelCase.ConvertName(mode.ToString());

        private static Answer NotFound() => new(StatusCodes.Status404NotFound, "There is nothing at this address.");

        private static Answer NotAllowed(string allowed) =>
            new(StatusCodes.Status405MethodNotAllowed, $"This address takes {allowed}.", Allow: allowed);

        /// <summary>The body, or null when it is not what the address takes.</summary>
        private static async Task<T?> ReadAsync<T>(HttpRequest request) where T : class
        {
            try
            {
                return await JsonSerializer.DeserializeAsync<T>(request.Body, Json);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private sealed record ChargeRequest(long? AmountInCents, string? Currency);

        private sealed record ModeRequest(string? Mode);
    }
}
