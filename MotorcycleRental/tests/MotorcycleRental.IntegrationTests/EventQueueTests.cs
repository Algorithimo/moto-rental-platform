using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// What the consumer of the worker does with an event that it could not handle, against a real broker and a real
/// database: a failure that can pass keeps the event in the queue, an event that cannot be handled is set aside.
/// </summary>
[Collection(ApiWithBrokerCollection.Name)]
public class EventQueueTests(ApiWithBrokerFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.StartCleanAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static MotorcycleCreatedEvent AnEvent() => new(Guid.NewGuid(), "MOTO-QUEUE", 2024, "Model A", "QUE1A23");

    /// <summary>The event of each stored notification, one entry for each notification.</summary>
    private Task<List<Guid?>> StoredAsync() => api.OnDatabaseAsync(db => db.MotorcycleEvents.Select(e => e.SourceEventId).ToListAsync());

    private static void AssertStoredOnce(IEnumerable<MotorcycleCreatedEvent> events, IEnumerable<Guid?> stored) =>
        Assert.Equal(events.Select(e => (Guid?)e.Id).Order(), stored.Order());

    [Theory]
    [InlineData(Outage.Closed)]
    [InlineData(Outage.Silent)]
    public async Task With_the_database_out_for_longer_than_three_attempts_each_event_is_stored_once_after_it_returns(Outage outage)
    {
        await using var worker = await api.StartWorkerOfItsOwnAsync();
        var before = AnEvent();
        MotorcycleCreatedEvent[] during = [AnEvent(), AnEvent(), AnEvent()];
        string Seen() => worker.Tell([before, .. during]);
        // The row is there before the worker knows that it stored it: shut in between, the outage would keep this event
        // at the head of the queue, and the others would never be tried (#337)
        worker.Probe.LoseTheNextAnswer();
        await worker.PublishAsync(before);
        await Eventually.TrueAsync(() => Task.FromResult(worker.Probe.Handled(before)), "the event sent before the outage handled to the end", seen: Seen);

        worker.Door.Shut(outage);
        foreach (var motorcycleCreated in during) await worker.PublishAsync(motorcycleCreated);
        await Eventually.TrueAsync(
            () => Task.FromResult(worker.Probe.FailuresOf(during[0]) >= 4 || worker.DeadLetters() > 0),
            "a fourth failure of the first event, or an event set aside", timeoutSeconds: 60, Seen);
        worker.Door.Open();

        await Eventually.TrueAsync(async () => (await StoredAsync()).Count + worker.DeadLetters() >= 4, "every event stored or set aside", timeoutSeconds: 30, Seen);
        Assert.Equal((4, 0), ((await StoredAsync()).Count, worker.DeadLetters()));
        AssertStoredOnce([before, .. during], await StoredAsync());
        Assert.Contains(worker.Log.Warnings, line => line.Contains(during[0].Id.ToString()) && line.Contains("stays in the queue"));
    }

    [Fact]
    public async Task With_many_events_waiting_one_is_handled_at_a_time()
    {
        await using var worker = await api.StartWorkerOfItsOwnAsync();
        worker.Probe.Hold();
        MotorcycleCreatedEvent[] events = [AnEvent(), AnEvent(), AnEvent(), AnEvent(), AnEvent()];

        foreach (var motorcycleCreated in events) await worker.PublishAsync(motorcycleCreated);

        await Eventually.TrueAsync(() => Task.FromResult(worker.Probe.Calls > 0 && worker.Probe.Calls + worker.Ready() == 5), "each event held by the worker or waiting in the queue");
        Assert.Equal((1, 4), (worker.Probe.Calls, worker.Ready()));
        worker.Probe.Release();
        await Eventually.TrueAsync(async () => (await StoredAsync()).Count == 5, "the five events stored");
        AssertStoredOnce(events, await StoredAsync());
        Assert.Equal(1, worker.Probe.MostAtOnce);
    }

    [Fact]
    public async Task An_event_that_cannot_be_read_is_set_aside_after_three_attempts_and_the_next_one_is_stored()
    {
        await using var worker = await api.StartWorkerOfItsOwnAsync();
        var next = AnEvent();

        worker.PublishText("this is not an event");
        await worker.PublishAsync(next);

        await Eventually.TrueAsync(async () => (await StoredAsync()).Count == 1, "the notification of the event sent after");
        AssertStoredOnce([next], await StoredAsync());
        Assert.Equal(("this is not an event", 3), worker.OnlyDeadLetter());
    }

    [Fact]
    public async Task An_event_whose_answer_was_lost_after_it_was_stored_is_stored_once()
    {
        await using var worker = await api.StartWorkerOfItsOwnAsync();
        MotorcycleCreatedEvent[] events = [AnEvent(), AnEvent()];
        worker.Probe.LoseTheNextAnswer();

        foreach (var motorcycleCreated in events) await worker.PublishAsync(motorcycleCreated);

        await Eventually.TrueAsync(async () => (await StoredAsync()).Contains(events[1].Id), "the notification of the event sent after");
        AssertStoredOnce(events, await StoredAsync());
        Assert.Equal((1, 3), (worker.Probe.FailuresOf(events[0]), worker.Probe.Calls));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_worker_stopped_before_an_event_is_finished_loses_nothing(bool whileItWaits)
    {
        await using var worker = await api.StartWorkerOfItsOwnAsync();
        var motorcycleCreated = AnEvent();
        if (whileItWaits) worker.Door.Shut(Outage.Closed); else worker.Probe.Hold();
        await worker.PublishAsync(motorcycleCreated);
        await Eventually.TrueAsync(() => Task.FromResult(whileItWaits ? worker.Log.Warnings.Any() : worker.Probe.Calls == 1), "the event in the hands of the worker");

        await worker.StopAsync();

        await Eventually.TrueAsync(() => Task.FromResult(worker.Ready() == 1), "the event back in the queue");
        worker.Door.Open();
        worker.Probe.Release(); // what the stopped worker was doing goes on, and meets everything closed
        await worker.StartAsync();
        await Eventually.TrueAsync(async () => (await StoredAsync()).Count == 1 && worker.Probe.Calls >= 2, "the notification stored after the new start");
        await Eventually.TrueAsync(() => Task.FromResult(worker.Probe.Now == 0 && worker.Ready() == 0), "nothing left to do");
        AssertStoredOnce([motorcycleCreated], await StoredAsync());
        Assert.Equal(0, worker.DeadLetters());
    }

    [Fact]
    public async Task The_broker_that_drops_while_an_event_is_handled_does_not_make_two_at_once_and_the_consumer_goes_on()
    {
        await using var worker = await api.StartWorkerOfItsOwnAsync();
        MotorcycleCreatedEvent[] events = [AnEvent(), AnEvent()];
        worker.Probe.Hold();
        foreach (var motorcycleCreated in events) await worker.PublishAsync(motorcycleCreated);
        await Eventually.TrueAsync(() => Task.FromResult(worker.Probe.Calls == 1), "the first event held");

        await api.WithTheBrokerStoppedAsync(() => Task.CompletedTask);

        // The client connects again by itself after five seconds; one ready: the other was delivered again
        await Eventually.TrueAsync(() => Task.FromResult((worker.Consumers(), worker.Ready()) == (1, 1)), "the consumer back, with one event", timeoutSeconds: 60);
        worker.Probe.Release();
        await Eventually.TrueAsync(async () => (await StoredAsync()).Count == 2, "the two events stored");
        var after = AnEvent();
        await worker.PublishAsync(after);
        await Eventually.TrueAsync(async () => (await StoredAsync()).Contains(after.Id), "the event sent after stored");
        AssertStoredOnce([.. events, after], await StoredAsync());
        Assert.Equal(1, worker.Probe.MostAtOnce);
    }

    [Fact]
    public async Task An_event_that_cannot_be_set_aside_stays_in_the_queue()
    {
        await using var worker = await api.StartWorkerOfItsOwnAsync();
        worker.RemoveTheDeadLetterQueue();

        worker.PublishText("this is not an event");

        await Eventually.TrueAsync(() => Task.FromResult(worker.Log.Warnings.Any(line => line.Contains("stays in the queue"))), "a warning that the event stays in the queue");
        worker.RestoreTheDeadLetterQueue();
        var after = AnEvent();
        await worker.PublishAsync(after);
        await Eventually.TrueAsync(async () => (await StoredAsync()).Count == 1, "the notification of the event sent after", timeoutSeconds: 30);
        AssertStoredOnce([after], await StoredAsync());
        Assert.Equal(("this is not an event", 3), worker.OnlyDeadLetter());
    }
}
