using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Infrastructure.Telemetry;
using MotorcycleRental.UnitTests.Support;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>What the dispatcher does with the events that wait, with no broker and no database.</summary>
public class OutboxDispatcherTests : IDisposable
{
    private static readonly FixedClock Now = FixedClock.On(2030, 6, 10);

    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly StubbornPublisher _publisher = new();

    private OutboxDispatcher Dispatcher(int batchSize = 20) =>
        new(_unitOfWork, _publisher, new OutboxSettings { BatchSize = batchSize }, Now, NullLogger<OutboxDispatcher>.Instance);

    private MotorcycleCreatedEvent[] Waiting(int count)
    {
        var events = Enumerable.Range(1, count)
            .Select(i => new MotorcycleCreatedEvent(Guid.NewGuid(), $"MOTO-{i:000}", 2024, "Model A", $"ABC1D{i:00}"))
            .ToArray();
        _unitOfWork.Outbox.Items.AddRange(events.Select(e => e.ToOutboxMessage()));
        return events;
    }

    [Fact]
    public async Task A_waiting_event_is_published_as_it_happened_and_marked_as_sent()
    {
        var registered = Waiting(1).Single();

        var result = await Dispatcher().DispatchAsync(TestContext.Current.CancellationToken);

        Assert.Equal(registered, Assert.Single(_publisher.Published));
        var row = _unitOfWork.Outbox.Items.Single();
        Assert.Equal((Now.GetUtcNow().UtcDateTime, 1, (string?)null), (row.SentAt, row.Attempts, row.LastError));
        Assert.Equal(new DispatchResult(1, Failed: false, MayHaveMore: false), result);
    }

    [Fact]
    public async Task An_event_that_fails_keeps_its_place_and_the_ones_after_it_wait()
    {
        var events = Waiting(3);
        _publisher.Refuses[events[1].Id] = new TimeoutException("The broker did not answer\nin time");

        var result = await Dispatcher().DispatchAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Failed);
        Assert.Equal([events[0]], _publisher.Published);
        var rows = _unitOfWork.Outbox.Items;
        Assert.Equal([1, 1, 0], rows.Select(r => r.Attempts));
        Assert.Equal([true, false, false], rows.Select(r => r.SentAt is not null));
        Assert.Equal("TimeoutException: The broker did not answer in time", rows[1].LastError);

        _publisher.Refuses.Clear();
        await Dispatcher().DispatchAsync(TestContext.Current.CancellationToken);

        Assert.Equal(events, _publisher.Published);
        Assert.Equal([1, 2, 1], rows.Select(r => r.Attempts));
    }

    [Fact]
    public async Task A_full_batch_says_that_more_may_wait()
    {
        var events = Waiting(3);

        var first = await Dispatcher(batchSize: 2).DispatchAsync(TestContext.Current.CancellationToken);
        var second = await Dispatcher(batchSize: 2).DispatchAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DispatchResult(2, Failed: false, MayHaveMore: true), first);
        Assert.Equal(new DispatchResult(1, Failed: false, MayHaveMore: false), second);
        Assert.Equal(events, _publisher.Published);
    }

    [Fact]
    public async Task An_event_of_an_unknown_type_is_a_failure_that_says_so()
    {
        _unitOfWork.Outbox.Items.Add(new OutboxMessage(Guid.NewGuid(), "SomethingElse", "{}", DateTime.UtcNow));

        var result = await Dispatcher().DispatchAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Failed);
        Assert.Equal("NotSupportedException: No event of type SomethingElse is known", _unitOfWork.Outbox.Items.Single().LastError);
    }

    [Fact]
    public async Task A_long_error_is_cut_to_what_the_row_holds()
    {
        var registered = Waiting(1).Single();
        _publisher.Refuses[registered.Id] = new TimeoutException(new string('x', 5000));

        await Dispatcher().DispatchAsync(TestContext.Current.CancellationToken);

        Assert.Equal(OutboxMessage.MaxErrorLength, _unitOfWork.Outbox.Items.Single().LastError!.Length);
    }

    [Fact]
    public async Task When_the_process_is_stopping_the_event_being_sent_is_finished_and_no_other_is_started()
    {
        var events = Waiting(3);
        using var stopping = new CancellationTokenSource();
        _publisher.AfterEach = stopping.Cancel;

        await Dispatcher().DispatchAsync(stopping.Token);

        Assert.Equal([events[0]], _publisher.Published);
        Assert.Equal([1, 0, 0], _unitOfWork.Outbox.Items.Select(r => r.Attempts));
        Assert.NotNull(_unitOfWork.Outbox.Items[0].SentAt);
    }

    /// <summary>With the telemetry turned on, as the worker has it.</summary>
    private static TracerProvider Telemetry() =>
        Sdk.CreateTracerProviderBuilder().SetSampler(TraceStart.NewSampler()).AddSource("MotorcycleRental.Events").Build();

    /// <summary>An event stored by a request, and the trace of that request.</summary>
    private ActivityTraceId WaitingOfARequest(ActivityTraceFlags flags = ActivityTraceFlags.Recorded)
    {
        using var request = new Activity("request").Start();
        request.ActivityTraceFlags = flags;
        Waiting(1);
        return request.TraceId;
    }

    [Fact]
    public async Task Each_event_is_published_inside_the_trace_it_was_stored_with()
    {
        using var telemetry = Telemetry();
        ActivityTraceId[] traces = [WaitingOfARequest(), WaitingOfARequest(), WaitingOfARequest(ActivityTraceFlags.None)];

        await Dispatcher().DispatchAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            [(traces[0], true), (traces[1], true), (traces[2], false)],
            _publisher.Inside.Select(span => (span!.TraceId, span.Recorded)));
        Assert.Equal(_unitOfWork.Outbox.Items.Select(row => row.TraceParent), _publisher.Inside.Select(span => span!.ParentId));
        Assert.All(_publisher.Inside, span => Assert.Equal(("send MotorcycleCreatedEvent", ActivityKind.Producer), (span!.DisplayName, span.Kind)));
        Assert.Null(Activity.Current);
    }

    [Fact]
    public async Task A_publication_that_fails_leaves_no_span_and_its_warning_has_the_trace_of_who_stored_the_event()
    {
        using var telemetry = Telemetry();
        var traces = new[] { WaitingOfARequest(), WaitingOfARequest() };
        _publisher.Refuses[_unitOfWork.Outbox.Items[1].Id] = new TimeoutException("The broker said something");
        var log = new RecordingLogger<OutboxDispatcher>();

        await new OutboxDispatcher(_unitOfWork, _publisher, new OutboxSettings(), Now, log).DispatchAsync(TestContext.Current.CancellationToken);

        Assert.Equal([true, false], _publisher.Inside.Select(span => span!.Recorded));
        var warning = Assert.Single(log.Entries.Zip(log.Traces), written => written.First.Level == LogLevel.Warning);
        Assert.Equal(traces[1], warning.Second);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-trace")]
    public async Task An_event_with_no_trace_or_with_one_that_cannot_be_read_is_sent(string? traceParent)
    {
        using var telemetry = Telemetry();
        var registered = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-001", 2024, "Model A", "ABC1D23");
        var row = registered.ToOutboxMessage();
        _unitOfWork.Outbox.Items.Add(new OutboxMessage(row.Id, row.Type, row.Payload, row.OccurredAt, traceParent));

        await Dispatcher().DispatchAsync(TestContext.Current.CancellationToken);

        Assert.Equal([registered], _publisher.Published);
        var span = Assert.Single(_publisher.Inside);
        Assert.Equal((true, default(ActivitySpanId)), (span!.Recorded, span.ParentSpanId));
    }

    /// <summary>Refuses the events it was told to refuse and records the others.</summary>
    private sealed class StubbornPublisher : IMessagePublisher
    {
        public Dictionary<Guid, Exception> Refuses { get; } = [];
        public List<IDomainEvent> Published { get; } = [];
        public Action AfterEach { get; set; } = () => { };

        /// <summary>The span each publication was made in.</summary>
        public List<Activity?> Inside { get; } = [];

        public Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent
        {
            Inside.Add(Activity.Current);
            if (Refuses.TryGetValue(message.Id, out var refusal)) return Task.FromException(refusal);
            Published.Add(message);
            AfterEach();
            return Task.CompletedTask;
        }
    }
}
