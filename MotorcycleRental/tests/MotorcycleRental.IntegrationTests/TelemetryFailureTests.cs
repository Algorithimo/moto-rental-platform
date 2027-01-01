using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.IntegrationTests.Support;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// When who receives the traces and the metrics fails (#41), the client gets what it gets with no telemetry: only
/// telemetry is lost.
/// </summary>
[Collection(ApiCollection.Name)]
public class TelemetryFailureTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private WebApplicationFactory<Program> HostThatSendsTo(Uri address, KeptSpans? spans = null, Action<IWebHostBuilder>? configure = null) => api.NewHost(b =>
    {
        b.SendsTelemetryTo(address, spans);
        configure?.Invoke(b);
    });

    /// <summary>One request, and the identifier of its trace.</summary>
    private static async Task<string> AskAsync(HttpClient client)
    {
        using var answer = await client.GetAsync("/api/rentals/plans", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return answer.Headers.GetValues("X-Request-ID").Single();
    }

    private static Task ReceivedAsync(Receiver receiver, string id) =>
        Eventually.TrueAsync(() => Task.FromResult(receiver.Spans(id) > 0), $"the trace {id} at the receiver");

    private async Task<Guid> ReadyToRentAsync()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        await api.Client.SignUpWithPhotoAsync();
        return motorcycle.Id;
    }

    [Theory]
    [InlineData("http://127.0.0.1:1")]
    [InlineData("http://nobody.invalid:18890")]
    public async Task With_nobody_at_the_address_the_API_starts_and_a_rental_is_created(string address)
    {
        var motorcycle = await ReadyToRentAsync();
        await using var host = HostThatSendsTo(new Uri(address));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("Idempotency-Key", "a-rental-with-nobody-at-the-address");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", TestContext.Current.CancellationToken)).StatusCode);
        var rental = await client.RentAsync(motorcycle);
        var repeated = await client.RentAsync(motorcycle);

        rental.AssertCreated();
        repeated.AssertCreated();
        Assert.Equal(rental.Id, repeated.Id);
        Assert.Equal(rental.Id, await api.OnDatabaseAsync(db => db.Rentals.Select(r => r.Id).SingleAsync()));
    }

    [Fact]
    public async Task A_silent_receiver_holds_no_request()
    {
        await using var receiver = await Receiver.StartAsync();
        receiver.BeSilent();
        var motorcycle = await ReadyToRentAsync();
        await using var host = HostThatSendsTo(receiver.Url);
        using var client = host.CreateClient();
        await ReceivedAsync(receiver, await AskAsync(client));
        var givenUp = receiver.GivenUp; // a batch of another host of the process may have come before

        var rental = await client.RentAsync(motorcycle);

        Assert.True(receiver.GivenUp == givenUp, "the receiver was to hold the first batch while the rental was made");
        rental.AssertCreated();
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
    }

    [Fact]
    public async Task With_the_queue_full_requests_are_answered()
    {
        await using var receiver = await Receiver.StartAsync();
        await using var host = HostThatSendsTo(receiver.Url, configure: b => b
            .UseSetting("OTEL_BSP_MAX_QUEUE_SIZE", "1").UseSetting("OTEL_BSP_MAX_EXPORT_BATCH_SIZE", "1"));
        using var client = host.CreateClient();
        // More than one request, because the queue has one place, and a span of another host of the process may be in it
        Task OneReceivedAsync(string what)
        {
            List<string> asked = [];
            return Eventually.TrueAsync(async () =>
            {
                asked.Add(await AskAsync(client));
                return asked.Any(id => receiver.Spans(id) > 0);
            }, what);
        }
        await OneReceivedAsync("a trace before the receiver is silent");
        receiver.BeSilent();
        await OneReceivedAsync("a trace that the silent receiver holds");
        var givenUp = receiver.GivenUp;

        List<string> whileFull = [];
        for (var i = 0; i < 20; i++) whileFull.Add(await AskAsync(client));

        Assert.True(receiver.GivenUp == givenUp, "the receiver was to hold one span while the others were asked");
        receiver.Answer = _ => Task.CompletedTask;
        await OneReceivedAsync("a trace asked after the span was given up");
        // one waited in the queue, and one more when the thread took a span out of it before the call
        Assert.InRange(whileFull.Sum(receiver.Spans), 0, 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_receiver_that_refuses_the_metrics_still_gets_the_traces(bool closesTheConnection)
    {
        await using var receiver = await Receiver.StartAsync();
        receiver.Answer = http =>
        {
            if (http.Request.Path != Receiver.Metrics) return Task.CompletedTask;
            if (closesTheConnection) http.Abort();
            else http.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Task.CompletedTask;
        };
        var motorcycle = await ReadyToRentAsync();
        await using var host = HostThatSendsTo(receiver.Url);
        using var client = host.CreateClient();
        await AskAsync(client);
        host.Services.GetRequiredService<MeterProvider>().ForceFlush();
        Assert.True(receiver.Has("http.server.request.duration", Receiver.Metrics), "the metrics were sent");

        using var rental = await client.PostAsJsonAsync("/api/rentals", new { motorcycleId = motorcycle, plan = "Days7" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, rental.StatusCode);
        await ReceivedAsync(receiver, rental.Headers.GetValues("X-Request-ID").Single());
    }

    [Fact]
    public async Task A_batch_whose_answer_was_lost_is_not_sent_again()
    {
        await using var receiver = await Receiver.StartAsync();
        receiver.Answer = http =>
        {
            http.Abort();
            return Task.CompletedTask;
        };
        await using var host = HostThatSendsTo(receiver.Url);
        using var client = host.CreateClient();
        var first = await AskAsync(client);
        await ReceivedAsync(receiver, first);
        receiver.Answer = _ => Task.CompletedTask;

        await ReceivedAsync(receiver, await AskAsync(client));

        Assert.Equal(1, receiver.Spans(first));
    }

    [Fact]
    public async Task A_receiver_that_comes_back_gets_the_next_trace()
    {
        var gone = await Receiver.StartAsync();
        await gone.DisposeAsync();
        var spans = new KeptSpans();
        await using var host = HostThatSendsTo(gone.Url, spans);
        using var client = host.CreateClient();
        var lost = await AskAsync(client);
        host.Services.GetRequiredService<TracerProvider>().ForceFlush();

        await using var back = await Receiver.StartAsync(gone.Url.Port);
        await ReceivedAsync(back, await AskAsync(client));

        Assert.Equal(0, back.Spans(lost));
        // what sends the traces is in no trace
        Assert.DoesNotContain(spans.All, s => s.Source.Name == "System.Net.Http" && Equals(s.GetTagItem("server.port"), gone.Url.Port));
    }

    [Fact]
    public async Task With_a_silent_receiver_the_API_ends_in_time()
    {
        await using var receiver = await Receiver.StartAsync();
        receiver.BeSilent();
        await using var host = HostThatSendsTo(receiver.Url);
        using var client = host.CreateClient();
        await ReceivedAsync(receiver, await AskAsync(client));
        await AskAsync(client);
        var watch = Stopwatch.StartNew();

        // What the end of the process waits for. Disposing the host of a test returns before it: the thread of the program does it
        host.Services.GetRequiredService<TracerProvider>().Dispose();
        host.Services.GetRequiredService<MeterProvider>().Dispose();

        // 6 s at most with the limit of 2 s for an attempt; 10 s, the limits of the library, without it
        Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(8));
    }
}
