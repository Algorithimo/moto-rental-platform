using System.Diagnostics;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// One trace from the request to the notification, through the outbox and RabbitMQ (#42). A provider listens to the whole
/// process, the worker of the suite included, so a test looks for its own trace and never counts all of them.
/// </summary>
[Collection(ApiWithBrokerCollection.Name)]
public class EventTraceTests(ApiWithBrokerFixture api) : IAsyncLifetime
{
    private const string Send = "send MotorcycleCreatedEvent";
    private const string Process = "process MotorcycleCreatedEvent";
    private const string Notification = "INSERT INTO \"MotorcycleEvents\"";

    private readonly KeptSpans _spans = new();
    private Receiver _receiver = null!;
    private WebApplicationFactory<Program> _host = null!;

    public async ValueTask InitializeAsync()
    {
        await api.StartCleanAsync();
        _receiver = await Receiver.StartAsync();
        _host = api.NewHost(b => b.SendsTelemetryTo(_receiver.Url, _spans));
    }

    public async ValueTask DisposeAsync()
    {
        await _host.DisposeAsync();
        await _receiver.DisposeAsync();
    }

    /// <summary>Registers a motorcycle of the cutoff year, and tells its id and the one of the trace of the request.</summary>
    private async Task<(Guid Motorcycle, string Trace)> RegisterAsync(string plate)
    {
        using var client = _host.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/admin/motorcycles",
            new { identifier = "MOTO-TRACE", year = 2024, model = "Model A", plate }, TestContext.Current.CancellationToken);
        var registered = await Answer.FromAsync(response);
        registered.AssertCreated();
        return (registered.Id, Assert.Single(response.Headers.GetValues("X-Request-ID")));
    }

    private static bool Is(Activity span, string command) => span.GetTagItem("db.query.text") is string text && text.Contains(command);

    private List<Activity> Named(string trace, string name) => [.. _spans.Of(trace).Where(s => s.DisplayName == name).OrderBy(s => s.StartTimeUtc)];

    private List<Activity> Notifications(string trace) => [.. _spans.Of(trace).Where(s => Is(s, Notification))];

    /// <summary>The spans leave in the order they end: a consumption is there after everything inside it.</summary>
    private Task ProcessedAsync(string trace, int times = 1, int timeoutSeconds = 20) =>
        Eventually.TrueAsync(() => Task.FromResult(Named(trace, Process).Count >= times), $"{times} consumptions in the trace", timeoutSeconds);

    private static object? Error(Activity span) => span.GetTagItem("error.type");

    [Fact]
    public async Task A_registration_is_one_trace_up_to_the_insert_of_the_notification()
    {
        const string plate = "TRC4E42";

        var (motorcycle, trace) = await RegisterAsync(plate);

        await ProcessedAsync(trace);
        var request = Assert.Single(_spans.Of(trace), s => s.Kind == ActivityKind.Server);
        var send = Assert.Single(Named(trace, Send));
        var process = Assert.Single(Named(trace, Process));
        var notification = Assert.Single(Notifications(trace));
        Assert.Equal(
            (process.SpanId, send.SpanId, request.SpanId, default(ActivitySpanId)),
            (notification.ParentSpanId, process.ParentSpanId, send.ParentSpanId, request.ParentSpanId));
        Assert.Contains(_spans.Of(trace), s => Is(s, "INSERT INTO \"Motorcycles\"") && s.ParentSpanId == request.SpanId);
        Assert.Equal((ActivityKind.Producer, ActivityKind.Consumer), (send.Kind, process.Kind));
        Assert.Equal(["rabbitmq", "send", "motorcycle.events:motorcycle.created", null], Messaging(send));
        Assert.Equal(["rabbitmq", "process", "motorcycle.events:motorcycle.created:motorcycle.created.2024", null], Messaging(process));

        await Eventually.TrueAsync(() => Task.FromResult(_receiver.Has(Notification) && _receiver.Has(Process)), "the notification at the receiver");
        var stored = await api.OnDatabaseAsync(db => db.MotorcycleEvents.AsNoTracking().SingleAsync(e => e.MotorcycleId == motorcycle));
        string[] content = [plate, motorcycle.ToString(), stored.SourceEventId.ToString()!];
        Assert.Equal([], content.Where(text => _receiver.Has(text)));
    }

    private static object?[] Messaging(Activity span) =>
        [span.GetTagItem("messaging.system.name"), span.GetTagItem("messaging.operation.type"), span.GetTagItem("messaging.destination.name"), Error(span)];
}
