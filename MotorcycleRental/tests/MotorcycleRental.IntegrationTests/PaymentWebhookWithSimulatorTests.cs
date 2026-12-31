using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The two sides of the contract of ADR 0012 together: the worker asks the real simulator for the charge, and the
/// simulator tells the API, on the real web server and with the clock of the system.
/// </summary>
[Collection(ApiWithBrokerCollection.Name)]
public sealed class PaymentWebhookWithSimulatorTests : IAsyncLifetime
{
    private readonly ApiWithBrokerFixture _api;
    private readonly RecordedLog _log = new();
    private readonly WebApplicationFactory<Program> _host;

    public PaymentWebhookWithSimulatorTests(ApiWithBrokerFixture api)
    {
        _api = api;
        _host = api.NewHost(b => b.ConfigureTestServices(services => services.AddSingleton<ILoggerFactory>(_log))).OnTheWebServer();
    }

    public async ValueTask InitializeAsync() => await _api.StartCleanAsync();

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    private Task<RunningSimulator> StartSimulatorAsync()
    {
        using var client = _host.CreateClient();
        return RunningSimulator.StartNewAsync(new Uri(client.BaseAddress!, SignedEvents.Address), _api.WebhookSecret);
    }

    private Task<WorkerOfItsOwn> StartWorkerAsync(RunningSimulator simulator, string askAgainAfter = "3600") => _api.StartWorkerOfItsOwnAsync(
        ("Payments:Provider", "Http"), ("Payments:Url", simulator.Url.ToString()), ("Payments:Secret", simulator.Secret),
        ("Payments:PollingIntervalSeconds", "0.1"), ("Payments:AskAgainAfterSeconds", askAgainAfter));

    private async Task<Payment> PaidAsync(Guid rental)
    {
        Payment payment = null!;
        await Eventually.TrueAsync(async () => (payment = await _api.PaymentOfAsync(rental)).Status == PaymentStatus.Paid, "the rental paid");
        return payment;
    }

    private Task UntilLoggedAsync(string text) => Eventually.TrueAsync(() => Task.FromResult(_log.Entries.Any(e => e.Text.Contains(text))), text);

    [Fact]
    public async Task A_charge_is_confirmed_by_the_simulator_and_the_rental_is_paid()
    {
        await using var simulator = await StartSimulatorAsync();
        await using var worker = await StartWorkerAsync(simulator);
        var rental = await _api.RentForSevenDaysAsync();

        Assert.Equal(HttpStatusCode.OK, (await _api.Client.PostAsync($"/api/rentals/{rental}/return", new { returnDate = "2030-06-14" })).Status);

        Assert.Equal(11400, (await PaidAsync(rental)).AmountInCents);
        Assert.Equal("Paid", (await _api.DriverNumber(1).ReadAsync($"/api/rentals/{rental}")).Data.GetProperty("paymentStatus").GetString());
    }

    [Fact]
    public async Task The_simulator_delivering_twice_or_out_of_order_pays_once()
    {
        await using var simulator = await StartSimulatorAsync();
        await using var worker = await StartWorkerAsync(simulator);

        await simulator.SetModeAsync("twice");
        var rental = Assert.Single(await _api.StoreChargesAsync(DateTime.UtcNow));
        var paid = await PaidAsync(rental);
        await UntilLoggedAsync($"The rental {rental} was already paid when the event {paid.EventId} arrived");
        var stored = await _api.PaymentOfAsync(rental);
        Assert.Equal((paid.EventId, paid.ConfirmedAt, paid.UpdatedAt), (stored.EventId, stored.ConfirmedAt, stored.UpdatedAt));

        // Two charges, and the event of the one asked for first arrives last
        await _api.ResetAsync();
        await simulator.SetModeAsync("outOfOrder");
        var rentals = await _api.StoreChargesAsync(DateTime.UtcNow, DateTime.UtcNow);
        var both = new[] { await PaidAsync(rentals[0]), await PaidAsync(rentals[1]) };
        Assert.NotEqual(both[0].EventId, both[1].EventId);
        Assert.All(rentals, r => Assert.Single(_log.Entries, e => e.Text.StartsWith($"The rental {r} was paid", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("invalidSignature", "signature")]
    [InlineData("oldEvent", "time")]
    public async Task The_simulator_with_a_bad_signature_or_an_old_event_pays_nothing_until_it_is_honest_again(string mode, string wrong)
    {
        await using var simulator = await StartSimulatorAsync();
        await using var worker = await StartWorkerAsync(simulator);
        await simulator.SetModeAsync(mode);
        var rental = Assert.Single(await _api.StoreChargesAsync(DateTime.UtcNow));

        await UntilLoggedAsync($"was refused: its {wrong} is not valid");
        Assert.Equal(PaymentStatus.Waiting, (await _api.PaymentOfAsync(rental)).Status);

        // The same event, in one of its next attempts
        await simulator.SetModeAsync("normal");
        await PaidAsync(rental);
    }

    [Fact]
    public async Task A_confirmation_that_never_arrives_leaves_the_rental_waiting_and_the_charge_is_asked_for_again()
    {
        // Its events go to a receiver of the test, which keeps them from the platform
        await using var simulator = await RunningSimulator.StartNewAsync();
        await using var worker = await StartWorkerAsync(simulator, askAgainAfter: "1");
        var rental = await _api.RentForSevenDaysAsync();
        Assert.Equal(HttpStatusCode.OK, (await _api.Client.PostAsync($"/api/rentals/{rental}/return", new { returnDate = "2030-06-18" })).Status);

        List<string> accepted = [];
        await Eventually.TrueAsync(() => Task.FromResult((accepted = [.. worker.EveryLog.Entries.Select(e => e.Text)
            .Where(t => t.StartsWith("The provider accepted the charge", StringComparison.Ordinal))]).Count >= 2), "the charge asked for again");

        // 200 is what the simulator says of a charge it already has
        Assert.EndsWith("answered 201", accepted[0]);
        Assert.All(accepted.Skip(1), line => Assert.EndsWith("answered 200", line));
        Assert.Equal("Waiting", (await _api.DriverNumber(1).ReadAsync($"/api/rentals/{rental}")).Data.GetProperty("paymentStatus").GetString());
    }
}
