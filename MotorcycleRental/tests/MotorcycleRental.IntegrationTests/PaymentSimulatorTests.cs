using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using MotorcycleRental.IntegrationTests.Support;
using MotorcycleRental.PaymentSimulator;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The payment simulator on its two real web servers, and a receiver of the test on another. No collection: it needs
/// no container.
/// </summary>
public sealed class PaymentSimulatorTests : IAsyncLifetime
{
    private const string OfTheCharges = "secret of the charges";
    private const string OfTheControls = "secret of the controls";
    private const string Good = """{"amountInCents":21000,"currency":"BRL"}""";

    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
    private readonly HttpClient _client = new();
    private readonly ConcurrentQueue<Delivery> _received = [];
    private WebApplication _receiver = null!;
    private Simulator _simulator = null!;

    /// <summary>What the receiver does with a delivery, by how many arrived; it acknowledges when nothing is said.</summary>
    private Func<HttpContext, Delivery, Task> _answer = (http, _) => Status(http, 204);

    private static Task Status(HttpContext http, int status)
    {
        http.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    private sealed record Delivery(string Path, string Id, long Time, string Signature, byte[] Body)
    {
        public Guid Rental => JsonDocument.Parse(Body).RootElement.GetProperty("data").GetProperty("rentalId").GetGuid();
    }

    public async ValueTask InitializeAsync()
    {
        _receiver = await RealWebServer.StartAsync(ReceiveAsync);
        _simulator = new Simulator(Settings());
        await _simulator.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _simulator.DisposeAsync();
        await _receiver.DisposeAsync();
        _client.Dispose();
    }

    private IConfiguration Settings(params (string Name, string Value)[] settings)
    {
        var values = new Dictionary<string, string?>
        {
            ["Webhook:Url"] = _receiver.Urls.Single() + "/payments",
            ["Webhook:Secret"] = "whsec_" + Convert.ToBase64String(_key),
            ["Charges:Secret"] = OfTheCharges,
            ["Controls:Secret"] = OfTheControls,
            ["Charges:Url"] = "http://127.0.0.1:0",
            ["Controls:Url"] = "http://127.0.0.1:0",
            ["Webhook:ConfirmAfterSeconds"] = "0.05",
            ["Webhook:FirstRetrySeconds"] = "0.05"
        };
        foreach (var (name, value) in settings) values[name] = value;
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private async Task ReceiveAsync(HttpContext http)
    {
        using var body = new MemoryStream();
        await http.Request.Body.CopyToAsync(body);
        var headers = http.Request.Headers;
        var delivery = new Delivery(http.Request.Path, headers["webhook-id"].Single()!, long.Parse(headers["webhook-timestamp"].Single()!, CultureInfo.InvariantCulture),
            headers["webhook-signature"].Single()!, body.ToArray());
        _received.Enqueue(delivery);
        await _answer(http, delivery);
    }

    private static HttpRequestMessage Request(HttpMethod method, Uri address, string? secret, string? body = null)
    {
        var request = new HttpRequestMessage(method, address);
        if (secret is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return request;
    }

    private Uri ChargeOf(Guid rental) => new(_simulator.ChargesAddress, $"/charges/{rental}");

    private Uri Mode => new(_simulator.ControlsAddress, "/mode");

    /// <summary>Sends a request, and checks that the answer says it is simulated.</summary>
    private async Task<(int Status, JsonElement Body)> SendAsync(HttpRequestMessage request)
    {
        using var answer = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        var body = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        Assert.True(body.GetProperty("simulated").GetBoolean());
        Assert.Equal((int)answer.StatusCode >= 400, body.TryGetProperty("error", out _));
        return ((int)answer.StatusCode, body);
    }

    private async Task<int> ChargeAsync(Guid rental, string body = Good) =>
        (await SendAsync(Request(HttpMethod.Put, ChargeOf(rental), OfTheCharges, body))).Status;

    private async Task SetModeAsync(string mode) =>
        Assert.Equal(200, (await SendAsync(Request(HttpMethod.Put, Mode, OfTheControls, $$"""{"mode":"{{mode}}"}"""))).Status);

    private Task ReceivedAsync(int deliveries) =>
        Eventually.TrueAsync(() => Task.FromResult(_received.Count >= deliveries), $"{deliveries} deliveries");

    /// <summary>What the header has to be, computed here over the bytes that arrived.</summary>
    private string SignatureOf(Delivery received)
    {
        byte[] signed = [.. Encoding.UTF8.GetBytes($"{received.Id}.{received.Time}."), .. received.Body];
        return "v1," + Convert.ToBase64String(HMACSHA256.HashData(_key, signed));
    }

    [Fact]
    public async Task A_charge_request_results_in_a_signed_webhook_at_the_configured_address()
    {
        var rental = Guid.NewGuid();

        Assert.Equal(201, await ChargeAsync(rental));
        await ReceivedAsync(1);

        var received = Assert.Single(_received);
        Assert.Equal("/payments", received.Path);
        Assert.Equal($"evt_{rental:N}", received.Id);
        Assert.Equal(SignatureOf(received), received.Signature);
        Assert.InRange(received.Time, DateTimeOffset.UtcNow.AddSeconds(-30).ToUnixTimeSeconds(), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var body = JsonDocument.Parse(received.Body).RootElement;
        Assert.Equal("payment.confirmed", body.GetProperty("type").GetString());
        var data = body.GetProperty("data");
        Assert.Equal((rental, 21000, "BRL", true), (received.Rental, data.GetProperty("amountInCents").GetInt32(),
            data.GetProperty("currency").GetString(), data.GetProperty("simulated").GetBoolean()));
    }

    [Fact]
    public async Task Every_answer_says_it_is_simulated()
    {
        var rental = Guid.NewGuid();

        // SendAsync checks the mark in each one
        Assert.Equal(201, await ChargeAsync(rental));
        Assert.Equal(200, await ChargeAsync(rental));
        Assert.Equal(409, await ChargeAsync(rental, """{"amountInCents":21001,"currency":"BRL"}"""));
        Assert.Equal(401, (await SendAsync(Request(HttpMethod.Put, ChargeOf(rental), null, Good))).Status);
        Assert.Equal(404, (await SendAsync(Request(HttpMethod.Put, new Uri(_simulator.ChargesAddress, "/charges/not-an-id"), OfTheCharges, Good))).Status);
        Assert.Equal(404, (await SendAsync(Request(HttpMethod.Get, new Uri(_simulator.ChargesAddress, "/"), OfTheCharges))).Status);
        Assert.Equal(405, (await SendAsync(Request(HttpMethod.Get, ChargeOf(rental), OfTheCharges))).Status);
        Assert.Equal(405, (await SendAsync(Request(HttpMethod.Delete, Mode, OfTheControls))).Status);
        Assert.Equal(413, await ChargeAsync(Guid.NewGuid(), $$"""{"amountInCents":21000,"currency":"BRL","note":"{{new string('x', 4096)}}"}"""));
        await SetModeAsync("refuse");
        Assert.Equal(422, await ChargeAsync(Guid.NewGuid()));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"currency":"BRL"}""")]
    [InlineData("""{"amountInCents":0,"currency":"BRL"}""")]
    [InlineData("""{"amountInCents":210.5,"currency":"BRL"}""")]
    [InlineData("""{"amountInCents":"21000","currency":"BRL"}""")]
    [InlineData("""{"amountInCents":21000}""")]
    [InlineData("""{"amountInCents":21000,"currency":"USD"}""")]
    [InlineData("""{"amountInCents":21000,"currency":"\ud800"}""")]
    public async Task A_charge_with_a_mistake_is_refused_and_nothing_is_stored(string body)
    {
        var rental = Guid.NewGuid();

        Assert.Equal(400, await ChargeAsync(rental, body));

        Assert.Equal(201, await ChargeAsync(rental));
    }

    [Fact]
    public async Task The_secret_of_another_use_is_refused_and_nothing_is_stored()
    {
        var rental = Guid.NewGuid();
        foreach (var secret in new[] { OfTheControls, "whsec_" + Convert.ToBase64String(_key), OfTheCharges + "x", "" })
        {
            Assert.Equal(401, (await SendAsync(Request(HttpMethod.Put, ChargeOf(rental), secret, Good))).Status);
            // The secret comes before the address and the body
            Assert.Equal(401, (await SendAsync(Request(HttpMethod.Get, new Uri(_simulator.ChargesAddress, "/other"), secret))).Status);
        }

        Assert.Equal(401, (await SendAsync(Request(HttpMethod.Put, Mode, OfTheCharges, """{"mode":"refuse"}"""))).Status);

        Assert.Equal(201, await ChargeAsync(rental));
    }

    [Fact]
    public async Task The_controls_are_not_at_the_address_of_the_charges()
    {
        foreach (var host in new[] { _simulator.ChargesAddress.Authority, _simulator.ControlsAddress.Authority })
        {
            var controlAtCharges = Request(HttpMethod.Put, new Uri(_simulator.ChargesAddress, "/mode"), OfTheCharges, """{"mode":"refuse"}""");
            controlAtCharges.Headers.Host = host;
            Assert.Equal(404, (await SendAsync(controlAtCharges)).Status);

            var withItsSecret = Request(HttpMethod.Get, new Uri(_simulator.ChargesAddress, "/mode"), OfTheControls);
            withItsSecret.Headers.Host = host;
            Assert.Equal(401, (await SendAsync(withItsSecret)).Status);

            var chargeAtControls = Request(HttpMethod.Put, new Uri(_simulator.ControlsAddress, $"/charges/{Guid.NewGuid()}"), OfTheControls, Good);
            chargeAtControls.Headers.Host = host;
            Assert.Equal(404, (await SendAsync(chargeAtControls)).Status);
        }
    }

    /// <summary>Another simulator, for a test that needs other settings.</summary>
    private async Task RestartAsync(params (string Name, string Value)[] settings)
    {
        await _simulator.DisposeAsync();
        _simulator = new Simulator(Settings(settings));
        await _simulator.StartAsync();
    }

    [Fact]
    public async Task A_receiver_that_fails_gets_the_event_again_until_it_acknowledges()
    {
        // With no wait to confirm, the first attempt starts before the charge is answered
        await RestartAsync(("Webhook:ConfirmAfterSeconds", "0"));
        _answer = (http, _) => Status(http, _received.Count < 3 ? 500 : 204);
        var refused = Guid.NewGuid();
        Assert.Equal(201, await ChargeAsync(refused));
        await ReceivedAsync(3);

        var port = new Uri(_receiver.Urls.Single()).Port;
        await _receiver.DisposeAsync();
        var unheard = Guid.NewGuid();
        Assert.Equal(201, await ChargeAsync(unheard));
        _receiver = await RealWebServer.StartAsync(ReceiveAsync, port);
        await ReceivedAsync(4);

        Assert.Equal([refused, refused, refused, unheard], _received.Select(r => r.Rental));
        Assert.All(_received, r => Assert.Equal(SignatureOf(r), r.Signature));
    }

    [Fact]
    public async Task A_charge_whose_event_keeps_failing_does_not_hold_the_event_of_another()
    {
        var failing = Guid.NewGuid();
        var good = Guid.NewGuid();
        _answer = (http, delivery) => Status(http, delivery.Rental == failing ? 500 : 204);

        await ChargeAsync(failing);
        await ReceivedAsync(1);
        await ChargeAsync(good);

        await Eventually.TrueAsync(() => Task.FromResult(_received.Any(r => r.Rental == good)), "the event of the other charge");
        var before = _received.Count(r => r.Rental == failing);
        await Eventually.TrueAsync(() => Task.FromResult(_received.Count(r => r.Rental == failing) > before), "one more attempt of the first");
        Assert.Single(_received, r => r.Rental == good);
    }

    [Fact]
    public async Task A_receiver_that_takes_too_long_or_whose_answer_is_lost_gets_the_same_event_again()
    {
        await RestartAsync(("Webhook:TimeoutSeconds", "0.5"));
        _answer = async (http, _) =>
        {
            switch (_received.Count)
            {
                // Takes longer than the sender waits
                case 1: await Task.Delay(TimeSpan.FromSeconds(30), http.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default); break;
                // Did the work, and its answer is lost
                case 2: http.Abort(); break;
                default: http.Response.StatusCode = 204; break;
            }
        };

        await ChargeAsync(Guid.NewGuid());
        await ReceivedAsync(3);

        Assert.Single(_received.Select(r => r.Id).Distinct());
        Assert.All(_received, r => Assert.Equal(_received.First().Body, r.Body));
        Assert.All(_received, r => Assert.Equal(SignatureOf(r), r.Signature));
    }


    [Theory]
    [InlineData(204)]
    [InlineData(500)]
    public async Task Out_of_order_the_event_of_the_second_charge_arrives_first(int answerToTheSecond)
    {
        await SetModeAsync("outOfOrder");

        // Two charges one after the other could change places by chance: five times in a row, no
        for (var pair = 0; pair < 5; pair++)
        {
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            _answer = (http, delivery) => Status(http, delivery.Rental == second ? answerToTheSecond : 204);
            _received.Clear();

            await ChargeAsync(first);
            await ChargeAsync(second);
            await Eventually.TrueAsync(() => Task.FromResult(_received.Any(r => r.Rental == first)), "the event that was held");

            Assert.Equal(second, _received.First(r => r.Rental == first || r.Rental == second).Rental);
            Assert.Single(_received, r => r.Rental == first);
        }
    }

    [Fact]
    public async Task The_mode_is_read_and_changed_and_an_unknown_one_changes_nothing()
    {
        async Task<string?> InUseAsync() => (await SendAsync(Request(HttpMethod.Get, Mode, OfTheControls))).Body.GetProperty("mode").GetString();

        Assert.Equal("normal", await InUseAsync());
        foreach (var mode in new[] { "refuse", "twice", "outOfOrder", "invalidSignature", "oldEvent", "oldEvent", "normal", "twice" })
        {
            var (status, body) = await SendAsync(Request(HttpMethod.Put, Mode, OfTheControls, $$"""{"mode":"{{mode}}"}"""));
            Assert.Equal((200, mode), (status, body.GetProperty("mode").GetString()));
            Assert.Equal(mode, await InUseAsync());
        }

        foreach (var wrong in new[] { """{"mode":"loud"}""", """{"mode":"Normal"}""", """{"mode":"0"}""", """{"mode":0}""", "{}", "null", "not json" })
        {
            Assert.Equal(400, (await SendAsync(Request(HttpMethod.Put, Mode, OfTheControls, wrong))).Status);
            Assert.Equal("twice", await InUseAsync());
        }

        await ChargeAsync(Guid.NewGuid());
        await ReceivedAsync(2);
        Assert.Single(_received.Select(r => r.Id).Distinct());
    }

    [Fact]
    public async Task Stopping_does_not_wait_for_the_next_attempt()
    {
        await RestartAsync(("Webhook:FirstRetrySeconds", "600"));
        _answer = (http, _) => Status(http, 500);
        await ChargeAsync(Guid.NewGuid());
        await ReceivedAsync(1);

        var charge = Request(HttpMethod.Put, ChargeOf(Guid.NewGuid()), OfTheCharges, Good);
        await _simulator.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<HttpRequestException>(() => SendAsync(charge));
        Assert.Single(_received);
    }

    [Fact]
    public async Task With_a_port_taken_nothing_stays_running()
    {
        // A free port for the charges, and for the controls the one that the receiver holds
        var other = await RealWebServer.StartAsync(http => Status(http, 204));
        var free = new Uri(other.Urls.Single());
        await other.DisposeAsync();

        await Assert.ThrowsAsync<IOException>(() => Simulator.RunAsync(
            Settings(("Charges:Url", free.ToString()), ("Controls:Url", _receiver.Urls.Single()))));

        // The port of the charges is free again
        await using var after = await RealWebServer.StartAsync(http => Status(http, 204), free.Port);
    }


    [Fact]
    public async Task A_redirect_is_not_followed_and_the_event_is_sent_again_to_the_configured_address()
    {
        _answer = (http, delivery) =>
        {
            if (delivery.Path != "/payments") return Status(http, 200);
            http.Response.Headers.Location = "/elsewhere";
            return Status(http, _received.Count < 2 ? 302 : 204);
        };

        await ChargeAsync(Guid.NewGuid());
        await ReceivedAsync(2);

        Assert.Equal(["/payments", "/payments"], _received.Select(r => r.Path));
        Assert.Single(_received.Select(r => r.Id).Distinct());
    }
}
