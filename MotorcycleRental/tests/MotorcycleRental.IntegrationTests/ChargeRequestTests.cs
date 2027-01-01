using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// From the return to the charge, with the worker, the database and the real simulator. What the simulator cannot do
/// on request comes from a receiver of the test.
/// </summary>
[Collection(ApiWithBrokerCollection.Name)]
public class ChargeRequestTests(ApiWithBrokerFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.StartCleanAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>A worker that asks this provider, at a pace for tests. A setting of the test counts before the ones here.</summary>
    private Task<WorkerOfItsOwn> StartWorkerAsync(Uri url, string secret, params (string Key, string Value)[] settings) =>
        api.StartWorkerOfItsOwnAsync([.. settings.Concat([
            ("Payments:Provider", "Http"), ("Payments:Url", url.ToString()), ("Payments:Secret", secret),
            ("Payments:PollingIntervalSeconds", "0.1"), ("Payments:AttemptTimeoutSeconds", "1"),
            ("Payments:FirstRetryDelaySeconds", "0.2"), ("Payments:MaxRetryDelaySeconds", "0.5")]).DistinctBy(s => s.Item1)]);

    private Task<Answer> ReturnAsync(Guid rental, string day = "2030-06-18") =>
        api.Client.PostAsync($"/api/rentals/{rental}/return", new { returnDate = day });

    /// <summary>The payment of the rental, once it is as the test says.</summary>
    private async Task<Payment> PaymentWhenAsync(Guid rental, Func<Payment, bool> isSo, string what)
    {
        Payment payment = null!;
        await Eventually.TrueAsync(async () => isSo(payment = await api.PaymentOfAsync(rental)), what);
        return payment;
    }

    private Task<Payment> AcceptedAsync(Guid rental) => PaymentWhenAsync(rental, p => p.AcceptedAt is not null, "the charge accepted");

    [Fact]
    public async Task A_return_is_charged_with_nobody_calling_anything()
    {
        await using var simulator = await RunningSimulator.StartNewAsync();
        await using var worker = await StartWorkerAsync(simulator.Url, simulator.Secret);
        var rental = await api.RentForSevenDaysAsync();

        var returned = await ReturnAsync(rental, "2030-06-14");

        Assert.Equal((HttpStatusCode.OK, 114m), (returned.Status, returned.Amount("finalAmount")));
        var payment = await AcceptedAsync(rental);
        Assert.Equal((PaymentStatus.Waiting, 0, (string?)null), (payment.Status, payment.Attempts, payment.LastError));
        await Eventually.TrueAsync(() => Task.FromResult(simulator.Confirmed.Count > 0), "the event of the charge");
        Assert.Equal((rental, 11400L), Assert.Single(simulator.Confirmed));
    }

    [Fact]
    public async Task A_return_registered_while_no_worker_runs_is_charged_when_one_starts()
    {
        await using var simulator = await RunningSimulator.StartNewAsync();
        var rental = await api.RentForSevenDaysAsync();
        Assert.Equal(HttpStatusCode.OK, (await ReturnAsync(rental)).Status);
        var waiting = await api.PaymentOfAsync(rental);
        Assert.Equal((0, (DateTime?)null), (waiting.Attempts, waiting.AcceptedAt));

        await using var worker = await StartWorkerAsync(simulator.Url, simulator.Secret);

        await AcceptedAsync(rental);
    }

    [Fact]
    public async Task A_charge_waits_while_the_provider_is_stopped_and_is_accepted_when_it_is_back()
    {
        await using var simulator = await RunningSimulator.StartNewAsync();
        // Windows takes about two seconds to say that nobody listens at a port
        await using var worker = await StartWorkerAsync(simulator.Url, simulator.Secret, ("Payments:AttemptTimeoutSeconds", "10"));
        var rental = await api.RentForSevenDaysAsync();
        await simulator.StopAsync();

        var returned = await ReturnAsync(rental);

        Assert.Equal((HttpStatusCode.OK, 210m), (returned.Status, returned.Amount("finalAmount")));
        var waiting = await PaymentWhenAsync(rental, p => p.Attempts >= 3, "three attempts with the provider stopped");
        Assert.Equal((PaymentStatus.Waiting, "no connection (ConnectionRefused)", (DateTime?)null), (waiting.Status, waiting.LastError, waiting.AcceptedAt));

        await simulator.StartAsync();

        var accepted = await AcceptedAsync(rental);
        Assert.Equal((0, (string?)null), (accepted.Attempts, accepted.LastError));
    }

    [Fact]
    public async Task A_charge_whose_answer_was_lost_is_asked_again_and_is_one_charge()
    {
        await using var simulator = await RunningSimulator.StartNewAsync();
        using var client = new HttpClient();
        var answered = new ConcurrentQueue<int>();
        // Between the two: every request reaches the simulator, and the first answer does not come back
        await using var between = await RealWebServer.StartAsync(async http =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(simulator.Url, http.Request.Path)) { Content = new StreamContent(http.Request.Body) };
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(http.Request.ContentType!);
            request.Headers.Authorization = AuthenticationHeaderValue.Parse(http.Request.Headers.Authorization!);
            using var answer = await client.SendAsync(request);
            answered.Enqueue((int)answer.StatusCode);
            if (answered.Count == 1) http.Abort();
            else http.Response.StatusCode = (int)answer.StatusCode;
        });
        await using var worker = await StartWorkerAsync(new Uri(between.Urls.Single()), simulator.Secret);
        var rental = Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));

        await AcceptedAsync(rental);

        // The simulator says 200 to a charge it already has
        Assert.Equal([201, 200], answered);
    }

    [Fact]
    public async Task A_charge_refused_for_good_is_not_asked_again_and_the_driver_can_rent()
    {
        await using var simulator = await RunningSimulator.StartNewAsync();
        await using var worker = await StartWorkerAsync(simulator.Url, simulator.Secret);
        await simulator.SetModeAsync("refuse");
        var refused = await api.RentForSevenDaysAsync();
        Assert.Equal(HttpStatusCode.OK, (await ReturnAsync(refused)).Status);
        await PaymentWhenAsync(refused, p => p.Status == PaymentStatus.Refused, "the charge refused");
        await simulator.SetModeAsync("normal");

        var motorcycle = await api.OnDatabaseAsync(db => db.Motorcycles.Select(m => m.Id).SingleAsync());
        var next = await api.Client.RentAsync(motorcycle);

        next.AssertCreated();
        Assert.Equal(HttpStatusCode.OK, (await ReturnAsync(next.Id)).Status);
        await AcceptedAsync(next.Id);
        var stored = await api.PaymentOfAsync(refused);
        Assert.Equal((PaymentStatus.Refused, 1, "answered 422", (DateTime?)null), (stored.Status, stored.Attempts, stored.LastError, stored.AcceptedAt));
        Assert.Equal(RentalStatus.Completed, await api.OnDatabaseAsync(db => db.Rentals.Where(r => r.Id == refused).Select(r => r.Status).SingleAsync()));
    }

    [Fact]
    public async Task A_charge_with_no_confirmation_is_asked_again_also_by_a_simulator_that_restarted()
    {
        await using var simulator = await RunningSimulator.StartNewAsync();
        await using var worker = await StartWorkerAsync(simulator.Url, simulator.Secret, ("Payments:AskAgainAfterSeconds", "1"));
        var rental = Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));
        IEnumerable<string> Accepted() => worker.EveryLog.Entries.Select(e => e.Text).Where(t => t.StartsWith("The provider accepted the charge", StringComparison.Ordinal));

        await Eventually.TrueAsync(() => Task.FromResult(Accepted().Count() >= 2), "the charge accepted twice");
        Assert.EndsWith("answered 201", Accepted().First());
        Assert.All(Accepted().Skip(1), line => Assert.EndsWith("answered 200", line));

        await simulator.StopAsync();
        await simulator.StartAsync();

        await Eventually.TrueAsync(() => Task.FromResult(Accepted().Count(line => line.EndsWith("answered 201", StringComparison.Ordinal)) == 2),
            "the charge accepted by a simulator that had forgotten it");
        var payment = await api.OnDatabaseAsync(db => db.Payments.AsNoTracking().SingleAsync());
        Assert.Equal((rental, PaymentStatus.Waiting), (payment.RentalId, payment.Status));
    }

    [Theory]
    [InlineData("stopped")]
    [InlineData("silent")]
    [InlineData("failing")]
    public async Task The_notification_of_a_motorcycle_arrives_while_the_provider_is_stopped_silent_or_failing(string provider)
    {
        await using var receiver = await RealWebServer.StartAsync(async http =>
        {
            if (provider == "silent") await Task.Delay(Timeout.Infinite, http.RequestAborted);
            http.Response.StatusCode = 503;
        });
        var url = new Uri(receiver.Urls.Single());
        if (provider == "stopped") await receiver.StopAsync(TestContext.Current.CancellationToken);
        await using var worker = await StartWorkerAsync(url, RunningSimulator.NewSecret());
        var rentals = await api.StoreChargesAsync(DateTime.UtcNow, DateTime.UtcNow);
        await PaymentWhenAsync(rentals[0], p => p.Attempts > 0, "the provider asked");

        var motorcycleCreated = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-CHARGE", 2024, "Model A", "CHG1A23");
        await worker.PublishAsync(motorcycleCreated);

        await Eventually.TrueAsync(() => api.OnDatabaseAsync(db => db.MotorcycleEvents.AnyAsync(e => e.SourceEventId == motorcycleCreated.Id)), "the notification stored");
        foreach (var rental in rentals)
        {
            var payment = await api.PaymentOfAsync(rental);
            Assert.Equal((PaymentStatus.Waiting, (DateTime?)null), (payment.Status, payment.AcceptedAt));
        }
    }

    /// <summary>A worker that tells its work to this receiver, and asks once for each charge while the test runs.</summary>
    private Task<WorkerOfItsOwn> StartWorkerWithTelemetryAsync(Uri provider, string secret, Receiver telemetry, string attemptSeconds = "1") =>
        StartWorkerAsync(provider, secret, ("Telemetry:OtlpEndpoint", telemetry.Url.ToString()), ("OTEL_BSP_SCHEDULE_DELAY", "100"),
            ("Payments:AttemptTimeoutSeconds", attemptSeconds), ("Payments:FirstRetryDelaySeconds", "600"), ("Payments:MaxRetryDelaySeconds", "600"));

    /// <summary>
    /// What follow.sh does with the id of a rental: the one trace of the lines that have it. That trace has the request
    /// for its charge, with the call to the provider under it, and reached the receiver.
    /// </summary>
    private static async Task<(string Trace, string Line)> TraceOfTheChargeAsync(WorkerOfItsOwn worker, Receiver telemetry, Guid rental, int port)
    {
        var line = Assert.Single(worker.EveryLog.Entries, e => e.Text.Contains(rental.ToString()));
        Assert.NotEqual(default, line.Trace);
        var trace = line.Trace.ToHexString();
        // The line is written before the span of the request ends, and the root comes after what is under it
        await Eventually.TrueAsync(() =>
        {
            var kept = worker.Spans.Of(trace);
            return Task.FromResult(kept.Any(s => s.DisplayName == "ask for charge") && telemetry.Spans(trace) >= kept.Count);
        }, "the whole trace of the charge at the receiver");
        var root = Assert.Single(worker.Spans.Of(trace), s => s.DisplayName == "ask for charge");
        var call = Assert.Single(worker.Spans.Of(trace), s => s.Source.Name == "System.Net.Http");
        Assert.Equal((default, root.SpanId, "PUT", port),
            (root.ParentSpanId, call.ParentSpanId, call.GetTagItem("http.request.method"), call.GetTagItem("server.port")));
        return (trace, line.Text);
    }

    private static bool AllTold(WorkerOfItsOwn worker, IEnumerable<Guid> rentals) =>
        rentals.All(rental => worker.EveryLog.Entries.Any(e => e.Text.Contains(rental.ToString())));

    [Fact]
    public async Task The_lines_of_each_rental_have_the_trace_of_its_own_call_and_no_id_leaves()
    {
        await using var telemetry = await Receiver.StartAsync();
        var (order, asked) = (new ConcurrentDictionary<string, int>(), 0);
        // Accepted, refused for good, no answer in time, and refused for what was sent: all asked for at once
        await using var provider = await RealWebServer.StartAsync(async http =>
        {
            var charge = order.GetOrAdd(http.Request.Path!, _ => Interlocked.Increment(ref asked));
            if (charge == 3) await Task.Delay(Timeout.Infinite, http.RequestAborted);
            http.Response.StatusCode = charge switch { 1 => 201, 2 => 422, _ => 401 };
        });
        var (url, secret) = (new Uri(provider.Urls.Single()), RunningSimulator.NewSecret());
        var rentals = await api.StoreChargesAsync([.. Enumerable.Repeat(DateTime.UtcNow, 4)]);

        await using var worker = await StartWorkerWithTelemetryAsync(url, secret, telemetry);

        await Eventually.TrueAsync(() => Task.FromResult(AllTold(worker, rentals)), "a line about each charge");
        var found = new List<(string Trace, string Line)>();
        foreach (var rental in rentals) found.Add(await TraceOfTheChargeAsync(worker, telemetry, rental, url.Port));
        Assert.Equal(4, found.Select(f => f.Trace).Distinct().Count());
        foreach (var ending in (string[])["answered 201", "for good", "no answer in 1 s", "answered 401"])
        {
            Assert.Single(found, f => f.Line.EndsWith(ending, StringComparison.Ordinal));
        }
        Assert.Equal([], rentals.Select(r => r.ToString()).Append(secret).Where(text => telemetry.Has(text)));
    }

    [Fact]
    public async Task With_no_connection_the_attempt_is_in_a_trace_with_the_call()
    {
        await using var telemetry = await Receiver.StartAsync();
        var rentals = await api.StoreChargesAsync(DateTime.UtcNow);

        // Windows takes about two seconds to say that nobody listens at a port
        await using var worker = await StartWorkerWithTelemetryAsync(new Uri("http://127.0.0.1:1"), RunningSimulator.NewSecret(), telemetry, "10");

        await Eventually.TrueAsync(() => Task.FromResult(AllTold(worker, rentals)), "a line about the charge");
        var (_, line) = await TraceOfTheChargeAsync(worker, telemetry, rentals[0], 1);
        Assert.EndsWith("no connection (ConnectionRefused)", line);
    }

    [Fact]
    public async Task No_entry_of_the_log_and_no_stored_error_has_the_secret()
    {
        var secret = RunningSimulator.NewSecret();
        const string ofTheProvider = "written by the provider";
        var (order, asked) = (new ConcurrentDictionary<string, int>(), 0);
        // One charge is told that the secret is wrong, one is refused, one has no answer and one is accepted
        await using var receiver = await RealWebServer.StartAsync(async http =>
        {
            var charge = order.GetOrAdd(http.Request.Path!, _ => Interlocked.Increment(ref asked));
            if (charge == 3) await Task.Delay(Timeout.Infinite, http.RequestAborted);
            http.Response.StatusCode = charge switch { 1 => 401, 2 => 422, _ => 201 };
            await http.Response.WriteAsync($"{ofTheProvider}: {http.Request.Headers.Authorization}");
        });
        await using var worker = await StartWorkerAsync(new Uri(receiver.Urls.Single()), secret);
        await api.StoreChargesAsync([.. Enumerable.Repeat(DateTime.UtcNow, 4)]);

        List<Payment> payments = [];
        await Eventually.TrueAsync(async () =>
        {
            payments = await api.OnDatabaseAsync(db => db.Payments.AsNoTracking().ToListAsync());
            return payments.Count(p => p.LastError is not null) == 3 && payments.Any(p => p.AcceptedAt is not null);
        }, "an answer of each kind");

        bool IsTold(string text) => worker.EveryLog.Entries.Any(e => $"{e.Text} {e.Exception}".Contains(text)) || payments.Any(p => p.LastError?.Contains(text) == true);
        Assert.False(IsTold(secret));
        Assert.False(IsTold(ofTheProvider));
        // The same search finds what is written: the log and the errors were looked at
        Assert.True(IsTold("answered 401"));
        worker.EveryLog.CreateLogger("Test").LogInformation("Authorization: Bearer {Secret}", secret);
        Assert.True(IsTold(secret));
    }
}
