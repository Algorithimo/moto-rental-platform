using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// Step 2 of the happy path through a real broker: the API stores the event with the motorcycle, the dispatcher of the
/// worker sends it, RabbitMQ routes, the consumer stores the notification.
/// </summary>
[Collection(ApiWithBrokerCollection.Name)]
public class MotorcycleNotificationTests(ApiWithBrokerFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.StartCleanAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task<OutboxMessage> EventOfAsync(Answer motorcycle) => api.OnDatabaseAsync(async db =>
        (await db.OutboxMessages.AsNoTracking().ToListAsync()).Single(m => m.Payload.Contains(motorcycle.Id.ToString())));

    private Task<int> NotificationsOfAsync(Answer motorcycle) =>
        api.OnDatabaseAsync(db => db.MotorcycleEvents.CountAsync(e => e.MotorcycleId == motorcycle.Id));

    private Task<int> NotificationsAsync() => api.OnDatabaseAsync(db => db.MotorcycleEvents.CountAsync());

    [Fact]
    public async Task A_motorcycle_of_the_cutoff_year_produces_one_stored_notification_and_its_event_is_marked_as_sent()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", year: 2024);

        await Eventually.TrueAsync(async () => await NotificationsAsync() >= 1, "a notification stored for the motorcycle of 2024");

        var stored = await api.OnDatabaseAsync(db => db.MotorcycleEvents.AsNoTracking().SingleAsync());
        Assert.Equal(motorcycle.Id, stored.MotorcycleId);
        Assert.Equal(2024, stored.Year);

        // The notification may be stored before the dispatcher marks what it sent
        await Eventually.TrueAsync(async () => (await EventOfAsync(motorcycle)).SentAt is not null, "the event marked as sent");
        var sent = await EventOfAsync(motorcycle);
        Assert.Equal((1, (string?)null, (Guid?)sent.Id), (sent.Attempts, sent.LastError, stored.SourceEventId));
    }

    [Fact]
    public async Task With_the_broker_stopped_a_registration_succeeds_and_its_notification_appears_after_the_broker_returns()
    {
        Answer motorcycle = null!;
        await api.WithTheBrokerStoppedAsync(async () =>
        {
            motorcycle = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", year: 2024);

            motorcycle.AssertCreated();
            await Eventually.TrueAsync(async () => (await EventOfAsync(motorcycle)).Attempts >= 2, "two failed attempts to send the event");
            var waiting = await EventOfAsync(motorcycle);
            Assert.Null(waiting.SentAt);
            Assert.False(string.IsNullOrWhiteSpace(waiting.LastError));
            Assert.Equal(1, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
            Assert.Equal(0, await NotificationsAsync());
        });

        // The clients of the broker connect again by themselves every five seconds
        await Eventually.TrueAsync(async () => await NotificationsOfAsync(motorcycle) == 1, "the notification after the broker returned", timeoutSeconds: 60);
        await Eventually.TrueAsync(async () => (await EventOfAsync(motorcycle)).SentAt is not null, "the event marked as sent");
    }

    private async Task<(int Waiting, int OldestAttempts)> OutboxAsync()
    {
        var state = await api.Client.GetFromJsonAsync<JsonElement>("/health/outbox", TestContext.Current.CancellationToken);
        return (state.GetProperty("waiting").GetInt32(), state.GetProperty("oldestAttempts").GetInt32());
    }

    private async Task<HttpStatusCode> ReadyAsync()
    {
        using var response = await api.Client.GetAsync("/health/ready", TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    [Fact]
    public async Task With_the_broker_stopped_the_attempts_of_the_oldest_event_grow_and_the_readiness_tells_only_of_the_broker()
    {
        await api.WithTheBrokerStoppedAsync(async () =>
        {
            (await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", year: 2024)).AssertCreated();

            var first = 0;
            await Eventually.TrueAsync(async () => (first = (await OutboxAsync()).OldestAttempts) >= 1, "a first attempt told", timeoutSeconds: 60);
            await Eventually.TrueAsync(async () => (await OutboxAsync()).OldestAttempts > first, "more attempts told after", timeoutSeconds: 60);
            Assert.Equal(1, (await OutboxAsync()).Waiting);
            // as it was before the outbox was told: the configured broker does not answer
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await ReadyAsync());
        });

        await Eventually.TrueAsync(async () => await OutboxAsync() == (0, 0), "nothing waiting after the broker returned", timeoutSeconds: 60);
        await Eventually.TrueAsync(async () => await ReadyAsync() == HttpStatusCode.OK, "ready again", timeoutSeconds: 60);
    }

    [Fact]
    public async Task An_event_published_twice_because_marking_it_failed_produces_one_notification()
    {
        api.FirstMarkingFails.Arm();

        var motorcycle = await api.Client.RegisterMotorcycleAsync(plate: "TWC1E23", identifier: "MOTO-TWICE", year: 2024);
        await Eventually.TrueAsync(async () => (await EventOfAsync(motorcycle)).SentAt is not null, "the event marked as sent the second time");
        // Handled after the two deliveries above: when its notification is stored, both were handled.
        var sentinel = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-AFTER", year: 2024);
        await Eventually.TrueAsync(async () => await NotificationsOfAsync(sentinel) == 1, "the notification of the motorcycle sent after");

        Assert.False(api.FirstMarkingFails.Armed, "The failure was not injected");
        var id = (await EventOfAsync(motorcycle)).Id;
        Assert.Equal([id, id], api.PublishedByTheWorker().OfType<MotorcycleCreatedEvent>().Where(e => e.MotorcycleId == motorcycle.Id).Select(e => e.Id));
        Assert.Equal(1, await NotificationsOfAsync(motorcycle));
    }

    [Fact]
    public async Task A_motorcycle_of_another_year_produces_none()
    {
        var other = await api.Client.RegisterMotorcycleAsync(plate: "XYZ9876", identifier: "MOTO-2023", year: 2023);
        // The consumer handles one message at a time, in order: when the notification of this second motorcycle
        // is stored, the message of the first has already been handled.
        var sentinel = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-2024", year: 2024);

        await Eventually.TrueAsync(async () => await NotificationsAsync() >= 1, "the notification of the motorcycle sent after");

        var stored = await api.OnDatabaseAsync(db => db.MotorcycleEvents.AsNoTracking().ToListAsync());
        Assert.Equal([sentinel.Id], stored.Select(e => e.MotorcycleId));
        Assert.DoesNotContain(stored, e => e.MotorcycleId == other.Id);
    }

    [Fact]
    public async Task A_worker_that_starts_removes_the_events_sent_long_ago()
    {
        var old = new OutboxMessage(Guid.NewGuid(), "Test", "{}", DateTime.UtcNow.AddDays(-31));
        old.MarkAsSent(DateTime.UtcNow.AddDays(-30));
        await api.OnDatabaseAsync(async db => { db.OutboxMessages.Add(old); await db.SaveChangesAsync(); });

        await using var worker = await api.StartWorkerOfItsOwnAsync();

        await Eventually.TrueAsync(
            async () => !await api.OnDatabaseAsync(db => db.OutboxMessages.AnyAsync(m => m.Id == old.Id)),
            "the event sent 30 days ago is removed");
    }

    [Fact]
    public async Task An_event_delivered_again_after_its_row_was_removed_is_stored_as_one_notification()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", year: 2024);
        await Eventually.TrueAsync(async () => await NotificationsOfAsync(motorcycle) == 1, "the notification of the first delivery");
        await Eventually.TrueAsync(async () => (await EventOfAsync(motorcycle)).SentAt is not null, "the event marked as sent");
        var sent = await EventOfAsync(motorcycle);
        await using (var scope = api.OnHost(services => services.CreateAsyncScope()))
        {
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Outbox
                .RemoveSentAsync(DateTime.UtcNow.AddDays(1), 500, TestContext.Current.CancellationToken);
        }

        Assert.False(await api.OnDatabaseAsync(db => db.OutboxMessages.AnyAsync(m => m.Id == sent.Id)));
        await api.PublishAsync(System.Text.Json.JsonSerializer.Deserialize<MotorcycleRental.Domain.Events.MotorcycleCreatedEvent>(sent.Payload)!);
        // Handled after the delivery above: when its notification is stored, that one was handled.
        var sentinel = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D24", identifier: "MOTO-AFTER", year: 2024);
        await Eventually.TrueAsync(async () => await NotificationsOfAsync(sentinel) == 1, "the notification of the motorcycle sent after");

        Assert.Equal(1, await NotificationsOfAsync(motorcycle));
    }

    [Fact]
    public async Task The_same_event_delivered_twice_stores_one_notification()
    {
        var delivered = new MotorcycleRental.Domain.Events.MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-TWICE", 2024, "Model A", "TWC1E23");

        await api.PublishAsync(delivered);
        await api.PublishAsync(delivered);
        // Handled after the two deliveries above: when its notification is stored, both were handled.
        var sentinel = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-AFTER", year: 2024);

        await Eventually.TrueAsync(
            async () => await api.OnDatabaseAsync(db => db.MotorcycleEvents.AnyAsync(e => e.MotorcycleId == sentinel.Id)),
            "the notification of the motorcycle sent after");

        var stored = await api.OnDatabaseAsync(db => db.MotorcycleEvents.AsNoTracking().ToListAsync());
        Assert.Single(stored, e => e.MotorcycleId == delivered.MotorcycleId);
        Assert.Equal(2, stored.Count);
    }

    [Fact]
    public async Task An_event_still_being_handled_when_a_test_starts_is_not_counted_by_it()
    {
        var left = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-LEFT", 2024, "Model A", "LFT1A23");
        var own = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-OWN", 2024, "Model A", "OWN1A23");
        Task start;
        api.Probe.Hold();
        // Released whatever happens: a held handler would stop every test that comes after
        try
        {
            var calls = api.Probe.Calls;
            await api.PublishAsync(left);
            await Eventually.TrueAsync(() => Task.FromResult(api.Probe.Calls > calls), "the event left behind in the hands of the handler");
            var published = api.PublishedByTheWorker().Count;

            start = api.StartCleanAsync();

            await Eventually.TrueAsync(
                () => Task.FromResult(start.IsCompleted || api.PublishedByTheWorker().Count > published),
                "the start of the next test ended, or sent something of its own");
        }
        finally
        {
            api.Probe.Release();
        }

        await start;
        await api.PublishAsync(own);
        await Eventually.TrueAsync(
            () => api.OnDatabaseAsync(db => db.MotorcycleEvents.AnyAsync(e => e.SourceEventId == own.Id)),
            "the notification of the event of this test");

        Assert.Equal([own.Id], await api.OnDatabaseAsync(db => db.MotorcycleEvents.Select(e => e.SourceEventId).ToListAsync()));
    }

    [Fact]
    public async Task An_event_that_no_queue_receives_is_not_taken_as_published()
    {
        var registered = new MotorcycleRental.Domain.Events.MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-LOST", 2024, "Model A", "LST1A23");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => api.PublishAsync(registered, routingKey: "no.queue.is.bound.to.this"));

        Assert.Contains("no.queue.is.bound.to.this", error.Message);
    }
}
