using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Events;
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

    /// <summary>
    /// Waits for the consumptions, and for the parent of every span: a span is kept when it ends, and the consumer may finish
    /// before who published has the confirmation.
    /// </summary>
    private Task ProcessedAsync(string trace, int times = 1, int timeoutSeconds = 20) => Eventually.TrueAsync(() =>
    {
        var spans = _spans.Of(trace);
        return Task.FromResult(Named(trace, Process).Count >= times
            && spans.All(s => s.ParentSpanId == default || spans.Any(parent => parent.SpanId == s.ParentSpanId)));
    }, $"{times} consumptions in the trace, and the parent of each span", timeoutSeconds);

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

    private Task<int> StoredAsync(Guid motorcycle) => api.OnDatabaseAsync(db => db.MotorcycleEvents.CountAsync(e => e.MotorcycleId == motorcycle));

    private Task<List<OutboxMessage>> RowsOfAsync(params string[] traces) => api.OnDatabaseAsync(async db =>
        (await db.OutboxMessages.AsNoTracking().OrderBy(m => m.OccurredAt).ToListAsync())
            .Where(m => traces.Any(trace => m.TraceParent?.Contains(trace) == true)).ToList());

    [Fact]
    public async Task With_the_broker_stopped_no_sending_is_in_the_trace_and_after_it_returns_only_the_one_that_worked()
    {
        var (motorcycle, trace, second) = (Guid.Empty, "", "");
        await api.WithTheBrokerStoppedAsync(async () =>
        {
            (motorcycle, trace) = await RegisterAsync("TRC1F42");
            (_, second) = await RegisterAsync("TRC8F42");
            await Eventually.TrueAsync(async () => (await RowsOfAsync(trace))[0].Attempts >= 2, "two failed attempts in the outbox");

            var waiting = await RowsOfAsync(trace, second);
            Assert.NotNull(waiting[0].LastError);
            // the one behind waits its turn
            Assert.Equal((0, (DateTime?)null), (waiting[1].Attempts, waiting[1].SentAt));
            await Eventually.TrueAsync(() => Task.FromResult(_spans.Of(trace).Any(s => s.Kind == ActivityKind.Server)), "the request in the trace");
            Assert.Empty(Named(trace, Send));
        });

        // The clients of the broker connect again by themselves every five seconds
        await ProcessedAsync(trace, timeoutSeconds: 60);
        await ProcessedAsync(second);
        var request = Assert.Single(_spans.Of(trace), s => s.Kind == ActivityKind.Server);
        var send = Assert.Single(Named(trace, Send));
        Assert.Equal((request.SpanId, (object?)null), (send.ParentSpanId, Error(send)));
        var process = Assert.Single(Named(trace, Process));
        Assert.Equal(send.SpanId, process.ParentSpanId);
        Assert.Equal(process.SpanId, Assert.Single(Notifications(trace)).ParentSpanId);
        Assert.Equal(1, await StoredAsync(motorcycle));
        // The marks are committed at the end of the round of the dispatcher, after the spans
        List<OutboxMessage> sent = [];
        await Eventually.TrueAsync(async () => (sent = await RowsOfAsync(trace, second)).All(row => row.SentAt is not null), "both events marked as sent");
        Assert.True(sent[0].Attempts >= 3, $"{sent[0].Attempts} attempts");
        Assert.True(sent[0].SentAt <= sent[1].SentAt, "the events were not sent in the order they were stored");
    }

    [Fact]
    public async Task An_event_still_being_handled_does_not_hold_the_rest_of_its_trace()
    {
        string trace;
        api.Probe.Hold();
        // Released whatever happens: a held handler would stop every test that comes after
        try
        {
            (_, trace) = await RegisterAsync("TRC2F42");

            await Eventually.TrueAsync(
                () => Task.FromResult(_receiver.Has(Send) && _receiver.Has("POST api/admin/motorcycles") && api.Probe.Now == 1),
                "the request and the sending at the receiver, with the event in the hands of the handler");
            Assert.False(_receiver.Has(Process), "a consumption that did not end was sent");
        }
        finally
        {
            api.Probe.Release();
        }

        await ProcessedAsync(trace);
        Assert.Equal(Assert.Single(Named(trace, Process)).SpanId, Assert.Single(Notifications(trace)).ParentSpanId);
    }

    [Fact]
    public async Task An_event_sent_twice_is_one_trace_with_both_attempts()
    {
        api.FirstMarkingFails.Arm();

        var (motorcycle, trace) = await RegisterAsync("TRC3F42");

        await ProcessedAsync(trace, times: 2);
        Assert.False(api.FirstMarkingFails.Armed, "The failure was not injected");
        var (sends, processes) = (Named(trace, Send), Named(trace, Process));
        Assert.Equal(2, sends.Count);
        Assert.Equal(sends.Select(s => s.SpanId), processes.Select(p => p.ParentSpanId));
        Assert.All(sends.Concat(processes), s => Assert.Null(Error(s)));
        Assert.Equal(processes[0].SpanId, Assert.Single(Notifications(trace)).ParentSpanId);
        Assert.Equal(1, await StoredAsync(motorcycle));
    }

    [Fact]
    public async Task A_sending_whose_confirmation_was_lost_is_not_in_the_trace_and_its_handling_stays()
    {
        api.LoseTheNextConfirmation();

        var (motorcycle, trace) = await RegisterAsync("TRC7F42");

        // The parent of the first consumption never comes, so ProcessedAsync would wait for ever
        await Eventually.TrueAsync(() => Task.FromResult(Named(trace, Process).Count >= 2 && Named(trace, Send).Count >= 1),
            "two consumptions and the sending that worked in the trace");
        var send = Assert.Single(Named(trace, Send));
        var processes = Named(trace, Process);
        Assert.Null(Error(send));
        Assert.Equal(2, processes.Count);
        Assert.DoesNotContain(_spans.Of(trace), s => s.SpanId == processes[0].ParentSpanId);
        Assert.Equal(send.SpanId, processes[1].ParentSpanId);
        Assert.Equal(processes[0].SpanId, Assert.Single(Notifications(trace)).ParentSpanId);
        Assert.Equal(1, await StoredAsync(motorcycle));
    }

    [Fact]
    public async Task A_delivery_whose_answer_was_lost_is_in_the_trace_twice()
    {
        api.Probe.LoseTheNextAnswer();

        var (motorcycle, trace) = await RegisterAsync("TRC4F42");

        await ProcessedAsync(trace, times: 2);
        var (send, processes) = (Assert.Single(Named(trace, Send)), Named(trace, Process));
        Assert.Equal([send.SpanId, send.SpanId], processes.Select(p => p.ParentSpanId));
        Assert.Equal(["Npgsql.NpgsqlException", null], processes.Select(Error));
        Assert.Equal(processes[0].SpanId, Assert.Single(Notifications(trace)).ParentSpanId);
        Assert.Equal(1, await StoredAsync(motorcycle));
    }

    [Fact]
    public async Task A_delivery_handled_while_the_broker_is_out_is_marked_and_comes_again()
    {
        await using var worker = await StartWorkerAsync();
        var registered = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-TRACE", 2024, "Model A", "TRC9F42");
        worker.Probe.Hold();
        await worker.PublishAsync(registered);
        await Eventually.TrueAsync(() => Task.FromResult(worker.Probe.Now == 1), "the event in the hands of the handler");

        await api.WithTheBrokerStoppedAsync(async () =>
        {
            worker.Probe.Release();
            await Eventually.TrueAsync(() => Task.FromResult(worker.Spans.All.Any(s => s.DisplayName == Process)), "the end of the consumption");
        });

        List<Activity> Processes() => [.. worker.Spans.All.Where(s => s.DisplayName == Process).OrderBy(s => s.StartTimeUtc)];
        await Eventually.TrueAsync(() => Task.FromResult(Processes().Count >= 2), "the second delivery", timeoutSeconds: 60);
        Assert.Equal(["RabbitMQ.Client.Exceptions.AlreadyClosedException", null], Processes().Select(Error));
        Assert.Equal(1, await StoredAsync(registered.MotorcycleId));
    }

    private Task<WorkerOfItsOwn> StartWorkerAsync() => api.StartWorkerOfItsOwnAsync(
        ("Telemetry:OtlpEndpoint", _receiver.Url.ToString()), ("OTEL_BSP_SCHEDULE_DELAY", "100"));

    [Fact]
    public async Task A_message_with_no_readable_trace_is_handled()
    {
        const string notRecorded = "0af7651916cd43dd8448eb211c80319c";
        await using var worker = await StartWorkerAsync();
        // The one that leaves no span is not the last, so what comes after it tells that it was handled
        object?[] headers = [null, 42, $"00-{notRecorded}-b7ad6b7169203331-00", "not-a-trace", new string('a', 1000)];

        foreach (var header in headers)
        {
            worker.PublishText(JsonSerializer.Serialize(new { id = Guid.NewGuid(), motorcycleId = Guid.NewGuid(), identifier = "MOTO-TRACE", year = 2024, model = "Model A", plate = "TRC5F42" }), header);
        }

        await Eventually.TrueAsync(() => api.OnDatabaseAsync(async db => await db.MotorcycleEvents.CountAsync() == headers.Length), "a notification for each message");
        List<Activity> Processes() => [.. worker.Spans.All.Where(s => s.DisplayName == Process)];
        await Eventually.TrueAsync(() => Task.FromResult(Processes().Count >= 4), "the consumptions of the messages with no trace");
        Assert.Equal(4, Processes().Count);
        Assert.All(Processes(), p => Assert.Equal((default, null), (p.ParentSpanId, Error(p))));
        Assert.Equal(4, Processes().Select(p => p.TraceId).Distinct().Count());
        Assert.Empty(worker.Spans.Of(notRecorded));
    }

    [Fact]
    public async Task An_event_set_aside_keeps_its_trace_and_tells_no_content()
    {
        const string trace = "4bf92f3577b34da6a3ce929d0e0e4736", sender = "00f067aa0ba902b7", body = "not an event of TRC6F42";
        await using var worker = await StartWorkerAsync();

        worker.PublishText(body, $"00-{trace}-{sender}-01");

        await Eventually.TrueAsync(() => Task.FromResult(worker.Spans.Of(trace).Any()), "the consumption in the trace of the message");
        var process = Assert.Single(worker.Spans.Of(trace));
        Assert.Equal((Process, sender, "System.Text.Json.JsonException"), (process.DisplayName, process.ParentSpanId.ToHexString(), Error(process)));
        Assert.Equal((body, 3), worker.OnlyDeadLetter(out var kept));
        Assert.Equal(process.Id, kept);
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.MotorcycleEvents.CountAsync()));
        await Eventually.TrueAsync(() => Task.FromResult(_receiver.Has("System.Text.Json.JsonException")), "the failure at the receiver");
        Assert.False(_receiver.Has("TRC6F42"), "the content of the message left the process");
        Assert.False(_receiver.Has("is an invalid"), "the message of the exception left the process");
    }
}
