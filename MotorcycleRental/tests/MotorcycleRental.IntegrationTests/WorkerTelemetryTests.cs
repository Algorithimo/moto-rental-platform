using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What the worker tells of its work when it has an address to send it to (#41).</summary>
[Collection(ApiWithBrokerCollection.Name)]
public class WorkerTelemetryTests(ApiWithBrokerFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.StartCleanAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task<WorkerOfItsOwn> StartWorkerAsync(RunningSimulator provider, Uri telemetry) => api.StartWorkerOfItsOwnAsync(
        ("Telemetry:OtlpEndpoint", telemetry.ToString()), ("OTEL_BSP_SCHEDULE_DELAY", "100"),
        ("Payments:Provider", "Http"), ("Payments:Url", provider.Url.ToString()), ("Payments:Secret", provider.Secret),
        ("Payments:PollingIntervalSeconds", "0.1"));

    private Task AcceptedAsync(Guid rental) =>
        Eventually.TrueAsync(async () => (await api.PaymentOfAsync(rental)).AcceptedAt is not null, "the charge accepted");

    [Fact]
    public async Task A_charge_is_a_trace_and_an_idle_look_at_the_database_is_not()
    {
        await using var receiver = await Receiver.StartAsync();
        await using var simulator = await RunningSimulator.StartNewAsync();
        await using var worker = await StartWorkerAsync(simulator, receiver.Url);
        var rental = Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));

        await AcceptedAsync(rental);

        await Eventually.TrueAsync(() => Task.FromResult(receiver.Has("moto-rental-worker", Receiver.Traces)), "the charge at the receiver");
        var charge = Assert.Single(worker.Spans.All, s => s.Source.Name == "System.Net.Http" && Equals(s.GetTagItem("server.port"), simulator.Url.Port));
        Assert.Equal(("PUT", 201), (charge.GetTagItem("http.request.method"), charge.GetTagItem("http.response.status_code")));
        // to find the charge, the worker looked: a look has nothing behind it
        Assert.DoesNotContain(worker.Spans.All, s => s.Source.Name == "Npgsql" && s.ParentSpanId == default);
        Assert.False(receiver.Has(simulator.Secret), "the secret of the charges left the process");
        Assert.False(receiver.Has(rental.ToString()), "the rental left the process");
    }

    [Fact]
    public async Task With_nobody_at_the_address_the_worker_stores_the_notification_and_asks_for_the_charge()
    {
        await using var simulator = await RunningSimulator.StartNewAsync();
        await using var worker = await StartWorkerAsync(simulator, new Uri("http://127.0.0.1:1"));
        var motorcycle = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-001", 2024, "Model A", "ABC1D23");
        var rental = Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));

        await worker.PublishAsync(motorcycle);

        await AcceptedAsync(rental);
        await Eventually.TrueAsync(() => api.OnDatabaseAsync(db => db.MotorcycleEvents.AnyAsync(e => e.MotorcycleId == motorcycle.MotorcycleId)), "the notification");
    }

    [Fact]
    public async Task With_a_silent_receiver_the_worker_stops_in_time()
    {
        await using var receiver = await Receiver.StartAsync();
        receiver.BeSilent();
        await using var simulator = await RunningSimulator.StartNewAsync();
        await using var worker = await StartWorkerAsync(simulator, receiver.Url);
        await AcceptedAsync(Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow)));
        await Eventually.TrueAsync(() => Task.FromResult(receiver.Has("moto-rental-worker", Receiver.Traces)), "the charge at the receiver");
        var watch = Stopwatch.StartNew();

        await worker.StopAsync();

        // 6 s at most with the limit of 2 s for an attempt; 10 s, the limits of the library, without it
        Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(8));
    }
}
