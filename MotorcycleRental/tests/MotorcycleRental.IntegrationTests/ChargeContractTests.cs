using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Infrastructure.Payments;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The contract of ADR 0012 with both real sides: what the platform sends, and the simulator, which shares no code with
/// it. What the simulator cannot do on request comes from a receiver of the test. No collection: it needs no container.
/// </summary>
public class ChargeContractTests
{
    private static HttpPaymentProvider Provider(Uri url, string secret, double timeoutSeconds = 10) =>
        new(new PaymentSettings { Url = url, Secret = secret, AttemptTimeout = TimeSpan.FromSeconds(timeoutSeconds) });

    private static Task<ChargeAnswer> AskAsync(HttpPaymentProvider provider, Guid rental, long amountInCents = 21000) =>
        provider.AskAsync(rental, amountInCents, TestContext.Current.CancellationToken);

    [Fact]
    public async Task The_simulator_accepts_the_charge_the_platform_asks_for_and_the_same_one_again()
    {
        await using var simulator = await RunningSimulator.StartNewAsync();
        using var provider = Provider(simulator.Url, simulator.Secret);
        var rental = Guid.NewGuid();

        Assert.Equal(new ChargeAnswer(ChargeOutcome.Accepted, "answered 201"), await AskAsync(provider, rental));
        Assert.Equal(new ChargeAnswer(ChargeOutcome.Accepted, "answered 200"), await AskAsync(provider, rental));

        await Eventually.TrueAsync(() => Task.FromResult(simulator.Confirmed.Count > 0), "the event of the charge");
        Assert.All(simulator.Confirmed, confirmed => Assert.Equal((rental, 21000L), confirmed));
    }

    [Fact]
    public async Task A_wrong_secret_another_amount_and_a_refusal_are_told_apart()
    {
        await using var simulator = await RunningSimulator.StartNewAsync();
        using var provider = Provider(simulator.Url, simulator.Secret);
        using var wrongSecret = Provider(simulator.Url, RunningSimulator.NewSecret());
        var rental = Guid.NewGuid();
        await AskAsync(provider, rental);

        Assert.Equal(new ChargeAnswer(ChargeOutcome.RequestRefused, "answered 401"), await AskAsync(wrongSecret, rental));
        Assert.Equal(new ChargeAnswer(ChargeOutcome.RequestRefused, "answered 409"), await AskAsync(provider, rental, 21001));
        await simulator.SetModeAsync("refuse");
        Assert.Equal(new ChargeAnswer(ChargeOutcome.RefusedForGood, "answered 422"), await AskAsync(provider, Guid.NewGuid()));
    }
}
