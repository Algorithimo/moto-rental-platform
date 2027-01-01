using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.IntegrationTests.Support;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// What the API tells of its work when it has an address to send it to (#41). A provider of traces listens to the whole
/// process, so a test looks for its own trace and never counts all of them.
/// </summary>
[Collection(ApiCollection.Name)]
public class TelemetryTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly string[] PartsOfAConnectionString = ["Username=", "Host="];

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_rental_is_one_trace_with_the_request_and_its_commands()
    {
        await using var receiver = await Receiver.StartAsync();
        var spans = new KeptSpans();
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        await api.Client.SignUpWithPhotoAsync();
        await using var host = api.NewHost(b => b.SendsTelemetryTo(receiver.Url, spans));
        using var client = host.CreateClient();

        using var answer = await client.PostAsJsonAsync("/api/rentals", new { motorcycleId = motorcycle.Id, plan = "Days7" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, answer.StatusCode);
        var id = Assert.Single(answer.Headers.GetValues("X-Request-ID"));
        await Eventually.TrueAsync(() => Task.FromResult(receiver.Spans(id) >= 3), "the request and its two commands at the receiver");
        var trace = spans.Of(id);
        var request = Assert.Single(trace, s => s.Kind == ActivityKind.Server);
        Assert.Equal(("POST api/rentals", "api/rentals", 201), (request.DisplayName, request.GetTagItem("http.route"), request.GetTagItem("http.response.status_code")));
        // a connection that is new leaves a span too, with no text of a command
        var commands = trace.Where(s => s.GetTagItem("db.query.text") is not null).OrderBy(s => s.StartTimeUtc).ToList();
        Assert.Equal(2, commands.Count);
        Assert.All(commands, c => Assert.Equal(request.SpanId, c.ParentSpanId));
        Assert.StartsWith("SELECT", (string)commands[0].GetTagItem("db.query.text")!);
        Assert.StartsWith("INSERT INTO \"Rentals\"", (string)commands[1].GetTagItem("db.query.text")!);
        Assert.True(receiver.Has("INSERT INTO \"Rentals\"", Receiver.Traces) && receiver.Has("moto-rental-api", Receiver.Traces));
    }

    [Fact]
    public async Task Health_and_refusals_by_the_limit_leave_no_span()
    {
        await using var receiver = await Receiver.StartAsync();
        await using var host = api.NewHost(b => b.SendsTelemetryTo(receiver.Url).UseSetting("RateLimit:PermitsPerMinute", "3"));
        using var client = host.CreateClient();
        async Task<(HttpStatusCode, string)> GetAsync(string path)
        {
            using var answer = await client.GetAsync(path, TestContext.Current.CancellationToken);
            return (answer.StatusCode, answer.Headers.GetValues("X-Request-ID").Single());
        }

        List<(HttpStatusCode Status, string Id)> health = [await GetAsync("/health"), await GetAsync("/HEALTH"), await GetAsync("/health/ready")];
        var received = await GetAsync("/api/rentals/plans");
        var last = await GetAsync("/api/rentals/plans");
        var refused = await GetAsync("/api/rentals/plans");

        Assert.All(health, h => Assert.Equal(HttpStatusCode.OK, h.Status));
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests), (received.Item1, last.Item1, refused.Item1));
        await Eventually.TrueAsync(() => Task.FromResult(receiver.Spans(last.Item2) > 0), "the last request that was let in");
        host.Services.GetRequiredService<TracerProvider>().ForceFlush();
        Assert.Equal(1, receiver.Spans(received.Item2));
        Assert.Equal([0, 0, 0, 0], health.Select(h => receiver.Spans(h.Id)).Append(receiver.Spans(refused.Item2)));
    }

    [Fact]
    public async Task The_metrics_tell_requests_calls_commands_and_the_runtime()
    {
        await using var receiver = await Receiver.StartAsync();
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        await using var host = api.NewHost(b => b.SendsTelemetryTo(receiver.Url)).OnTheWebServer();
        using var client = host.CreateClient();
        await client.SignUpWithPhotoAsync();
        (await client.RentAsync(motorcycle.Id)).AssertCreated();

        Assert.True(host.Services.GetRequiredService<MeterProvider>().ForceFlush());

        string[] expected =
        [
            "http.server.request.duration", "kestrel.active_connections", "http.client.request.duration", "db.client.operation.duration",
            "db.client.connection.count", "dotnet.process.memory.working_set", "moto-rental-api", "api/rentals"
        ];
        Assert.Equal([], expected.Where(name => !receiver.Has(name, Receiver.Metrics)));
        Assert.Equal([], PartsOfAConnectionString.Where(text => receiver.Has(text)));
    }

    [Fact]
    public async Task With_no_address_nothing_is_registered()
    {
        await using var host = api.NewHost(_ => { });

        Assert.Null(host.Services.GetService<TracerProvider>());
        Assert.Null(host.Services.GetService<MeterProvider>());
    }
}
