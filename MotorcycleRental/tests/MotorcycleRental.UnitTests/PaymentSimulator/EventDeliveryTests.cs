using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using MotorcycleRental.PaymentSimulator;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.PaymentSimulator;

public class EventDeliveryTests
{
    private static readonly DateTimeOffset Start = new(2030, 6, 18, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid Rental = Guid.Parse("0a1b2c3d-0000-4000-8000-000000000067");
    private const string EventId = "evt_0a1b2c3d000040008000000000000067";

    private readonly byte[] _key = RandomNumberGenerator.GetBytes(24);
    private readonly Clock _clock = new(Start);
    private readonly Receiver _receiver = new();
    private readonly RecordingLogger<EventDelivery> _log = new();
    private readonly Charges _charges = new();
    private readonly EventDelivery _delivery;

    public EventDeliveryTests() => _delivery = NewDelivery();

    private EventDelivery NewDelivery()
    {
        var settings = SimulatorSettings.Read(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Webhook:Url"] = "http://receiver.test/payments",
            ["Webhook:Secret"] = "whsec_" + Convert.ToBase64String(_key),
            ["Charges:Secret"] = "of the charges",
            ["Controls:Secret"] = "of the controls"
        }).Build());
        return new EventDelivery(settings, _receiver, _clock, _log);
    }

    /// <summary>Asks for the charge, and waits for its event to be told or given up when there is one to send.</summary>
    private async Task ChargeAsync(Guid? rental = null)
    {
        _charges.Ask(rental ?? Rental, 21000, refuse: false, out var toSend);
        if (toSend is not null) await _delivery.DeliverAsync(toSend, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_accepted_charge_is_told_by_one_signed_event()
    {
        await ChargeAsync();

        var received = Assert.Single(_receiver.Received);
        Assert.Equal("POST http://receiver.test/payments", received.Address);
        Assert.Equal("application/json", received.ContentType);
        Assert.Equal(EventId, received.Id);
        Assert.Equal(
            """{"type":"payment.confirmed","timestamp":"2030-06-18T14:00:02Z","data":{"rentalId":"0a1b2c3d-0000-4000-8000-000000000067","amountInCents":21000,"currency":"BRL","simulated":true}}""",
            Encoding.UTF8.GetString(received.Body));
        Assert.Equal(Start.AddSeconds(2), received.Time);
        Assert.Equal(SignatureOf(received), received.Signature);
        Assert.Equal([TimeSpan.FromSeconds(2)], _clock.Waits);
    }

    /// <summary>What the header has to be, computed here over the bytes that arrived.</summary>
    private string SignatureOf(Delivery received)
    {
        byte[] signed = [.. Encoding.UTF8.GetBytes($"{received.Id}.{received.Time.ToUnixTimeSeconds()}."), .. received.Body];
        return "v1," + Convert.ToBase64String(HMACSHA256.HashData(_key, signed));
    }

    private sealed record Delivery(string Address, string? ContentType, string Id, DateTimeOffset Time, string Signature, byte[] Body);

    /// <summary>The network and the receiver: keeps what arrives and gives the answer the test wants.</summary>
    private sealed class Receiver : HttpMessageHandler
    {
        public List<Delivery> Received { get; } = [];

        /// <summary>The answer to a delivery; it acknowledges when nothing is said.</summary>
        public Func<HttpResponseMessage> Answer { get; set; } = () => new HttpResponseMessage(HttpStatusCode.NoContent);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Received.Add(new Delivery(
                $"{request.Method} {request.RequestUri}",
                request.Content!.Headers.ContentType?.ToString(),
                Assert.Single(request.Headers.GetValues("webhook-id")),
                DateTimeOffset.FromUnixTimeSeconds(long.Parse(Assert.Single(request.Headers.GetValues("webhook-timestamp")))),
                Assert.Single(request.Headers.GetValues("webhook-signature")),
                await request.Content.ReadAsByteArrayAsync(cancellationToken)));
            return Answer();
        }
    }

    /// <summary>A clock that ends each wait at once: it records the wait and moves its own time on.</summary>
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public List<TimeSpan> Waits { get; } = [];

        public override DateTimeOffset GetUtcNow() => _now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Waits.Add(dueTime);
            _now += dueTime;
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
