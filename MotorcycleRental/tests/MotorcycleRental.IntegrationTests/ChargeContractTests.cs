using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Http;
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

    /// <summary>What the platform makes of a server that answers this.</summary>
    private static async Task<ChargeAnswer> AnswerOfAsync(RequestDelegate server, double timeoutSeconds = 10)
    {
        await using var app = await RealWebServer.StartAsync(server);
        using var provider = Provider(new Uri(app.Urls.Single()), RunningSimulator.NewSecret(), timeoutSeconds);
        return await AskAsync(provider, Guid.NewGuid());
    }

    [Fact]
    public async Task A_silent_provider_a_closed_port_a_503_and_a_redirect_are_failures()
    {
        Assert.Equal(new ChargeAnswer(ChargeOutcome.Failed, "answered 503"), await AnswerOfAsync(async http =>
        {
            http.Response.StatusCode = 503;
            await http.Response.WriteAsync("what the provider writes is not told");
        }));

        var redirected = 0;
        await using (var target = await RealWebServer.StartAsync(_ => { Interlocked.Increment(ref redirected); return Task.CompletedTask; }))
        {
            var elsewhere = target.Urls.Single();
            Assert.Equal(new ChargeAnswer(ChargeOutcome.Failed, "answered 307"), await AnswerOfAsync(http =>
            {
                (http.Response.StatusCode, http.Response.Headers.Location) = (307, elsewhere);
                return Task.CompletedTask;
            }));
        }
        Assert.Equal(0, redirected);

        Assert.Equal(new ChargeAnswer(ChargeOutcome.Failed, "no answer in 0.3 s"),
            await AnswerOfAsync(http => Task.Delay(Timeout.Infinite, http.RequestAborted), timeoutSeconds: 0.3));

        var lost = await AnswerOfAsync(http => { http.Abort(); return Task.CompletedTask; });
        Assert.Equal(ChargeOutcome.Failed, lost.Outcome);
        Assert.StartsWith("no answer (", lost.Detail);

        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var closed = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using var nobody = Provider(new Uri($"http://127.0.0.1:{closed}"), RunningSimulator.NewSecret());
        Assert.Equal(new ChargeAnswer(ChargeOutcome.Failed, "no connection (ConnectionRefused)"), await AskAsync(nobody, Guid.NewGuid()));
    }

    [Fact]
    public async Task Told_to_stop_it_answers_nothing()
    {
        using var stopping = new CancellationTokenSource();
        await using var app = await RealWebServer.StartAsync(async http =>
        {
            await stopping.CancelAsync();
            await Task.Delay(Timeout.Infinite, http.RequestAborted);
        });
        using var provider = Provider(new Uri(app.Urls.Single()), RunningSimulator.NewSecret());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.AskAsync(Guid.NewGuid(), 21000, stopping.Token));
    }

    [Fact]
    public async Task A_body_that_never_ends_does_not_hold_the_answer()
    {
        var watch = Stopwatch.StartNew();

        var answer = await AnswerOfAsync(async http =>
        {
            http.Response.StatusCode = 201;
            while (!http.RequestAborted.IsCancellationRequested)
            {
                await http.Response.WriteAsync(new string('x', 1000));
                await Task.Delay(20);
            }
        }, timeoutSeconds: 5);

        Assert.Equal(new ChargeAnswer(ChargeOutcome.Accepted, "answered 201"), answer);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(4), $"The answer took {watch.Elapsed.TotalSeconds} s");
    }
}
