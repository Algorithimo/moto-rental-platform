using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MotorcycleRental.PaymentSimulator;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.PaymentSimulator;

public class EventDeliveryTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2030, 6, 18, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid Rental = Guid.Parse("0a1b2c3d-0000-4000-8000-000000000067");
    private const string EventId = "evt_0a1b2c3d000040008000000000000067";

    private readonly byte[] _key = RandomNumberGenerator.GetBytes(24);
    private readonly Clock _clock = new(Start);
    private readonly Receiver _receiver = new();

    public void Dispose() => _receiver.Dispose();
    private readonly RecordingLogger<EventDelivery> _log = new();
    private readonly Charges _charges = new();
    private readonly ModeInUse _mode = new();
    private readonly SimulatorSettings _settings;
    private readonly EventDelivery _delivery;

    public EventDeliveryTests()
    {
        _settings = SimulatorSettings.Read(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Webhook:Url"] = "http://receiver.test/payments",
            ["Webhook:Secret"] = "whsec_" + Convert.ToBase64String(_key),
            ["Charges:Secret"] = "of the charges",
            ["Controls:Secret"] = "of the controls"
        }).Build());
        _delivery = new EventDelivery(_settings, _charges, _mode, _receiver, _clock, _log);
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

    private static HttpResponseMessage Status(int status) => new((HttpStatusCode)status);

    private static TimeSpan[] Seconds(params int[] seconds) => [.. seconds.Select(s => TimeSpan.FromSeconds(s))];

    [Theory]
    [InlineData(400)]
    [InlineData(500)]
    [InlineData(302)]
    [InlineData(null)]
    public async Task An_event_that_is_not_acknowledged_is_sent_again_waiting_longer_each_time_and_then_stops(int? status)
    {
        _receiver.Answer = () => status is { } s ? Status(s) : throw new HttpRequestException("nobody listens, on purpose");

        await ChargeAsync();

        Assert.Equal(8, _receiver.Received.Count);
        // The first is the wait to confirm; after the eighth attempt there is none.
        Assert.Equal(Seconds(2, 5, 10, 20, 40, 80, 160, 320), _clock.Waits);
        var last = _log.Entries[^1];
        Assert.Equal(LogLevel.Warning, last.Level);
        Assert.Contains(EventId, last.Text);
        Assert.Contains(Rental.ToString(), last.Text);
    }

    [Fact]
    public async Task It_stops_when_the_event_is_acknowledged()
    {
        _receiver.Answer = () => Status(_receiver.Received.Count < 3 ? 500 : 200);

        await ChargeAsync();

        Assert.Equal(3, _receiver.Received.Count);
        Assert.Equal(Seconds(2, 5, 10), _clock.Waits);
        Assert.DoesNotContain(_log.Entries, e => e.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task The_log_tells_each_attempt_and_no_secret_signature_or_body()
    {
        _receiver.Answer = () => Status(_receiver.Received.Count < 2 ? 503 : 204);

        await ChargeAsync();

        Assert.Contains(_log.Lines, line => line.Contains(EventId) && line.Contains("attempt 1") && line.Contains("503"));
        Assert.Contains(_log.Lines, line => line.Contains(EventId) && line.Contains("attempt 2") && line.Contains("204"));
        Assert.All(_log.Lines, line => Assert.DoesNotContain(Convert.ToBase64String(_key), line));
        Assert.All(_log.Lines, line => Assert.DoesNotContain("v1,", line));
        Assert.All(_log.Lines, line => Assert.DoesNotContain("payment.confirmed", line));
    }

    [Fact]
    public async Task Each_attempt_is_signed_with_its_own_time_and_keeps_its_id_and_body()
    {
        _receiver.Answer = () => Status(_receiver.Received.Count < 3 ? 500 : 204);

        await ChargeAsync();

        // Confirmed at 2 s; then 5 s and 10 s more
        Assert.Equal([Start.AddSeconds(2), Start.AddSeconds(7), Start.AddSeconds(17)], _receiver.Received.Select(r => r.Time));
        Assert.All(_receiver.Received, r => Assert.Equal(SignatureOf(r), r.Signature));
        Assert.All(_receiver.Received, r => Assert.Equal(EventId, r.Id));
        Assert.All(_receiver.Received, r => Assert.Equal(_receiver.Received[0].Body, r.Body));
    }

    [Theory]
    [InlineData("30", 30)]
    [InlineData("1", 5)]
    [InlineData("315360000", 3600)] // ten years
    [InlineData("Tue, 18 Jun 2030 14:01:32 GMT", 90)] // the first attempt is at 14:00:02
    [InlineData("Tue, 18 Jun 2030 13:00:00 GMT", 5)]
    [InlineData("later", 5)]
    public async Task Retry_After_makes_the_wait_longer_and_never_shorter(string retryAfter, int seconds)
    {
        _receiver.Answer = () =>
        {
            if (_receiver.Received.Count > 1) return Status(204);
            var refusal = Status(429);
            refusal.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
            return refusal;
        };

        await ChargeAsync();

        Assert.Equal(Seconds(2, seconds), _clock.Waits);
    }

    private bool AskedAgainItIsSent()
    {
        Assert.Equal(ChargeOutcome.Repeated, _charges.Ask(Rental, 21000, refuse: false, out var toSend));
        return toSend is not null;
    }

    [Fact]
    public async Task Asked_again_while_the_event_is_on_its_way_nothing_more_is_sent()
    {
        var sentAgain = new List<bool>();
        _clock.OnWait = () => sentAgain.Add(AskedAgainItIsSent());
        _receiver.Answer = () =>
        {
            sentAgain.Add(AskedAgainItIsSent());
            return Status(_receiver.Received.Count < 2 ? 500 : 204);
        };

        await ChargeAsync();

        // Waiting to confirm, in the first attempt, between attempts, in the second attempt
        Assert.Equal([false, false, false, false], sentAgain);
    }

    [Theory]
    [InlineData(500, 8)]
    [InlineData(204, 1)]
    public async Task Asked_again_after_its_way_ended_the_same_event_is_sent_with_no_new_confirmation(int status, int attempts)
    {
        _receiver.Answer = () => Status(status);
        await ChargeAsync();
        Assert.Equal(attempts, _receiver.Received.Count);
        _clock.Waits.Clear();

        _receiver.Answer = () => Status(204);
        await ChargeAsync();

        Assert.Equal(attempts + 1, _receiver.Received.Count);
        Assert.Equal((EventId, SignatureOf(_receiver.Received[^1])), (_receiver.Received[^1].Id, _receiver.Received[^1].Signature));
        Assert.Equal(_receiver.Received[0].Body, _receiver.Received[^1].Body);
        Assert.Empty(_clock.Waits);
    }

    [Fact]
    public async Task A_failure_nobody_expected_does_not_keep_the_event_on_its_way()
    {
        _receiver.Answer = () => throw new InvalidOperationException("broken, on purpose");

        await ChargeAsync();

        var entry = Assert.Single(_log.Entries, e => e.Level == LogLevel.Error);
        Assert.Contains(EventId, entry.Text);
        Assert.Equal("broken, on purpose", entry.Exception!.Message);
        _receiver.Answer = () => Status(204);
        await ChargeAsync();
        Assert.Equal(2, _receiver.Received.Count);
    }

    [Fact]
    public async Task Told_to_stop_it_ends_with_no_error()
    {
        using var stopping = new CancellationTokenSource();
        _receiver.Answer = () => { stopping.Cancel(); return Status(500); };
        _charges.Ask(Rental, 21000, refuse: false, out var toSend);

        await _delivery.DeliverAsync(toSend!, stopping.Token);

        Assert.Single(_receiver.Received);
        Assert.DoesNotContain(_log.Entries, e => e.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task After_a_restart_the_same_charge_has_the_same_event_id()
    {
        await ChargeAsync();

        // Nothing is kept: a new table of charges and a new sender, as after a restart
        var after = new Charges();
        Assert.Equal(ChargeOutcome.Created, after.Ask(Rental, 21000, refuse: false, out var toSend));
        await new EventDelivery(_settings, after, _mode, _receiver, _clock, _log).DeliverAsync(toSend!, TestContext.Current.CancellationToken);

        Assert.Equal([EventId, EventId], _receiver.Received.Select(r => r.Id));
        // Confirmed again, at another time
        Assert.NotEqual(_receiver.Received[0].Body, _receiver.Received[1].Body);
    }

    [Theory]
    [InlineData(DeliveryMode.Normal, 1, true, 0)]
    [InlineData(DeliveryMode.Twice, 2, true, 0)]
    [InlineData(DeliveryMode.InvalidSignature, 1, false, 0)]
    [InlineData(DeliveryMode.OldEvent, 1, true, -3600)]
    public async Task Each_mode_makes_the_delivery_it_names(DeliveryMode mode, int deliveries, bool goodSignature, int secondsOff)
    {
        _mode.Current = mode;

        await ChargeAsync();

        Assert.Equal(deliveries, _receiver.Received.Count);
        Assert.All(_receiver.Received, r =>
        {
            Assert.Equal(EventId, r.Id);
            Assert.StartsWith("v1,", r.Signature);
            Assert.Equal(goodSignature, r.Signature == SignatureOf(r));
            Assert.Equal(Start.AddSeconds(2 + secondsOff), r.Time);
            Assert.Equal(_receiver.Received[0].Body, r.Body);
        });
    }

    [Fact]
    public async Task The_second_copy_is_not_repeated()
    {
        _mode.Current = DeliveryMode.Twice;
        _receiver.Answer = () => Status(_receiver.Received.Count == 2 ? 204 : 500);

        await ChargeAsync();

        // Refused, acknowledged, and the second copy, refused
        Assert.Equal(3, _receiver.Received.Count);
        Assert.Equal(Seconds(2, 5), _clock.Waits);
    }

    [Theory]
    [InlineData(DeliveryMode.InvalidSignature)]
    [InlineData(DeliveryMode.OldEvent)]
    public async Task Back_to_normal_the_next_attempt_is_good(DeliveryMode mode)
    {
        _mode.Current = mode;
        _receiver.Answer = () =>
        {
            _mode.Current = DeliveryMode.Normal;
            return Status(_receiver.Received.Count < 2 ? 400 : 204);
        };

        await ChargeAsync();

        Assert.Equal(2, _receiver.Received.Count);
        var good = _receiver.Received[1];
        Assert.Equal((SignatureOf(good), Start.AddSeconds(7)), (good.Signature, good.Time));
    }

    [Fact]
    public async Task A_held_event_with_no_other_goes_alone_after_a_minute()
    {
        _mode.Current = DeliveryMode.OutOfOrder;

        await ChargeAsync();

        Assert.Equal(Start.AddSeconds(62), Assert.Single(_receiver.Received).Time);
        Assert.Equal(Seconds(2, 60), _clock.Waits);
        Assert.Contains(EventId, Assert.Single(_log.Entries, e => e.Level == LogLevel.Warning).Text);

        // It holds nobody after it: the next one is held in its turn, for its own minute
        await ChargeAsync(Guid.NewGuid());
        Assert.Equal(Seconds(2, 60, 2, 60), _clock.Waits);
    }

    [Fact]
    public async Task A_charge_that_comes_while_the_one_that_went_alone_is_still_sent_again_is_held_too()
    {
        _mode.Current = DeliveryMode.OutOfOrder;
        _receiver.Answer = () => Status(_receiver.Received.Count < 2 ? 500 : 204);
        _receiver.OnDelivery = async () =>
        {
            // During the second attempt of the first charge
            if (_receiver.Received.Count == 2) await ChargeAsync(Guid.NewGuid());
        };

        await ChargeAsync();

        // The first is confirmed, held and sent again; the second is confirmed and held for its own minute
        Assert.Equal(Seconds(2, 60, 5, 2, 60), _clock.Waits);
        Assert.Equal(3, _receiver.Received.Count);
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

        /// <summary>What happens between a delivery and its answer.</summary>
        public Func<Task> OnDelivery { get; set; } = () => Task.CompletedTask;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Received.Add(new Delivery(
                $"{request.Method} {request.RequestUri}",
                request.Content!.Headers.ContentType?.ToString(),
                Assert.Single(request.Headers.GetValues("webhook-id")),
                DateTimeOffset.FromUnixTimeSeconds(long.Parse(Assert.Single(request.Headers.GetValues("webhook-timestamp")), CultureInfo.InvariantCulture)),
                Assert.Single(request.Headers.GetValues("webhook-signature")),
                await request.Content.ReadAsByteArrayAsync(cancellationToken)));
            await OnDelivery();
            return Answer();
        }
    }

    /// <summary>A clock that ends each wait at once: it records the wait and moves its own time on.</summary>
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public List<TimeSpan> Waits { get; } = [];

        /// <summary>What happens while the code waits.</summary>
        public Action OnWait { get; set; } = () => { };

        public override DateTimeOffset GetUtcNow() => _now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Waits.Add(dueTime);
            OnWait();
            _now += dueTime;
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
