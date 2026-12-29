using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The line of waiting events against the real database: its order, and who may take from it.</summary>
[Collection(ApiCollection.Name)]
public class OutboxTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static OutboxMessage Waiting(int number) => new(Guid.NewGuid(), "Test", $$"""{"number":{{number}}}""", DateTime.UtcNow);

    private async Task<List<Guid>> StoreWaitingAsync(int count)
    {
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
        {
            var message = Waiting(i);
            await api.OnDatabaseAsync(async db => { db.OutboxMessages.Add(message); await db.SaveChangesAsync(); });
            ids.Add(message.Id);
        }
        return ids;
    }

    private async Task<bool> WithPendingAsync(int max, Func<IReadOnlyList<OutboxMessage>, Task> work)
    {
        await using var scope = api.OnHost(services => services.CreateAsyncScope());
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Outbox.WithPendingAsync(max, work);
    }

    private Task<int> WaitingAsync() => api.OnDatabaseAsync(db => db.OutboxMessages.CountAsync(m => m.SentAt == null));

    [Fact]
    public async Task The_waiting_events_are_handed_over_oldest_first_and_what_changed_in_them_is_stored()
    {
        var ids = await StoreWaitingAsync(5);

        var first = new List<Guid>();
        await WithPendingAsync(3, pending =>
        {
            first.AddRange(pending.Select(m => m.Id));
            pending[0].MarkAsSent(DateTime.UtcNow);
            pending[1].MarkAsFailed("Something: went wrong");
            return Task.CompletedTask;
        });
        var second = new List<Guid>();
        await WithPendingAsync(10, pending => { second.AddRange(pending.Select(m => m.Id)); return Task.CompletedTask; });

        Assert.Equal(ids.Take(3), first);
        Assert.Equal(ids.Skip(1), second);
        var failed = await api.OnDatabaseAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == ids[1]));
        Assert.Equal((1, "Something: went wrong", (DateTime?)null), (failed.Attempts, failed.LastError, failed.SentAt));
    }

    [Fact]
    public async Task While_one_caller_works_another_gets_nothing_and_does_not_wait()
    {
        await StoreWaitingAsync(2);
        bool? secondWorked = null;

        var firstWorked = await WithPendingAsync(1, async _ =>
            secondWorked = await WithPendingAsync(1, _ => throw new InvalidOperationException("The second caller was given events")));

        Assert.True(firstWorked);
        Assert.False(secondWorked);
        Assert.Equal(2, await WaitingAsync());
    }

    [Fact]
    public async Task When_the_work_fails_nothing_of_it_is_stored_and_the_next_caller_may_work()
    {
        await StoreWaitingAsync(1);

        await Assert.ThrowsAsync<TimeoutException>(() => WithPendingAsync(1, pending =>
        {
            pending[0].MarkAsSent(DateTime.UtcNow);
            throw new TimeoutException();
        }));

        Assert.Equal(1, await WaitingAsync());
        Assert.True(await WithPendingAsync(1, _ => Task.CompletedTask));
    }

    private async Task<OutboxLine> ReadLineAsync()
    {
        await using var scope = api.OnHost(services => services.CreateAsyncScope());
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Outbox.ReadLineAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Stores an event of the given time, already tried this many times. The line is the order of the calls.</summary>
    private Task StoreAsync(DateTime occurredAt, int attempts = 0, bool sent = false) => api.OnDatabaseAsync(async db =>
    {
        var message = new OutboxMessage(Guid.NewGuid(), "Test", "{}", occurredAt);
        for (var i = 0; i < attempts; i++) message.MarkAsFailed("Something: went wrong");
        if (sent) message.MarkAsSent(occurredAt);
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync();
    });

    private static readonly DateTime Noon = new(2030, 6, 10, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task With_only_sent_events_the_line_is_empty()
    {
        await StoreAsync(Noon, sent: true);

        Assert.Equal(OutboxLine.Empty, await ReadLineAsync());
    }

    [Fact]
    public async Task The_line_counts_the_waiting_events_only_and_its_first_is_the_first_of_the_order_of_sending()
    {
        await StoreAsync(Noon.AddHours(-3), sent: true);
        await StoreAsync(Noon, attempts: 4);
        await StoreAsync(Noon.AddHours(-2), attempts: 1); // older, but behind in the line
        await StoreAsync(Noon.AddHours(1));

        Assert.Equal(new OutboxLine(3, Noon, 4), await ReadLineAsync());
    }

    [Fact]
    public async Task The_line_is_read_in_one_trip_while_a_dispatcher_holds_its_transaction()
    {
        await StoreAsync(Noon);
        await StoreAsync(Noon);
        var trips = new DatabaseTrips();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(api.ConnectionString).AddInterceptors(trips.Interceptors).Options);
        OutboxLine? during = null;

        await WithPendingAsync(20, async pending =>
        {
            // what the dispatcher changed and did not store yet
            pending[0].MarkAsSent(Noon);
            during = await new OutboxRepository(db).ReadLineAsync(TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        });

        Assert.Equal(new OutboxLine(2, Noon, 0), during);
        Assert.Equal(["SELECT OutboxMessages"], trips.Take());
    }

    private async Task<DispatchResult> DispatchAsync(IMessagePublisher publisher, int batchSize = 20,
        TimeProvider? clock = null, ILogger<OutboxDispatcher>? logger = null)
    {
        await using var scope = api.OnHost(services => services.CreateAsyncScope());
        return await new OutboxDispatcher(scope.ServiceProvider.GetRequiredService<IUnitOfWork>(), publisher,
            new OutboxSettings { BatchSize = batchSize }, clock ?? TimeProvider.System, logger ?? NullLogger<OutboxDispatcher>.Instance).DispatchAsync();
    }

    [Fact]
    public async Task A_round_of_the_dispatcher_writes_the_age_of_the_oldest_waiting_event_read_from_the_database()
    {
        await StoreAsync(Noon, attempts: 2);
        var log = new RecordingLogger();

        await DispatchAsync(new RecordingPublisher(), clock: new MovableClock(Noon.AddSeconds(75)), logger: log);

        Assert.Contains("Events wait in the outbox; the oldest has waited 75 s and was tried 2 times", log.Messages);
    }

    private sealed class RecordingLogger : ILogger<OutboxDispatcher>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }

    /// <summary>Registers motorcycles through the API and tells their ids in order.</summary>
    private async Task<List<Guid>> RegisterAsync(int count)
    {
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
            ids.Add((await api.Client.RegisterMotorcycleAsync(plate: $"ABC1D{i:00}", identifier: $"MOTO-{i:000}")).Id);
        return ids;
    }

    private async Task<int> RemoveSentAsync(DateTime sentUntil, int max = 500)
    {
        await using var scope = api.OnHost(services => services.CreateAsyncScope());
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Outbox
            .RemoveSentAsync(sentUntil, max, TestContext.Current.CancellationToken);
    }

    private Task<List<string>> TypesAsync() =>
        api.OnDatabaseAsync(db => db.OutboxMessages.Select(m => m.Type).Order().ToListAsync());

    /// <summary>An event whose type names it, sent at the instant given or still waiting.</summary>
    private Task StoreNamedAsync(string name, DateTime? sentAt, int attempts = 0) => api.OnDatabaseAsync(async db =>
    {
        var message = new OutboxMessage(Guid.NewGuid(), name, "{}", Noon.AddYears(-5));
        for (var i = 0; i < attempts; i++) message.MarkAsFailed("Something: went wrong");
        if (sentAt is { } instant) message.MarkAsSent(instant);
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync();
    });

    [Fact]
    public async Task An_event_goes_when_the_time_after_it_was_sent_has_passed_and_one_that_waits_never_does()
    {
        await StoreNamedAsync("sent before", Noon.AddSeconds(-1));
        await StoreNamedAsync("sent at the limit", Noon);
        await StoreNamedAsync("sent after", Noon.AddSeconds(1));
        await StoreNamedAsync("waiting", sentAt: null);
        await StoreNamedAsync("waiting after failures", sentAt: null, attempts: 50);

        Assert.Equal(2, await RemoveSentAsync(Noon));

        Assert.Equal(["sent after", "waiting", "waiting after failures"], await TypesAsync());
    }

    [Fact]
    public async Task One_round_removes_no_more_events_than_its_limit_and_repeated_rounds_finish()
    {
        foreach (var age in new[] { 3, 5, 1, 4, 2 }) await StoreNamedAsync($"{age}", Noon.AddHours(-age));

        Assert.Equal(2, await RemoveSentAsync(Noon, 2));
        Assert.Equal(["1", "2", "3"], await TypesAsync());
        Assert.Equal(2, await RemoveSentAsync(Noon, 2));
        Assert.Equal(1, await RemoveSentAsync(Noon, 2));
        Assert.Equal(0, await RemoveSentAsync(Noon, 2));
    }

    [Fact]
    public async Task With_removals_running_the_waiting_events_are_sent_in_the_order_they_were_stored()
    {
        var motorcycles = await RegisterAsync(12);
        var publisher = new RecordingPublisher();
        var removed = 0;
        using var sent = new CancellationTokenSource();
        var removals = Task.Run(async () =>
        {
            // a limit in the future: each event goes as soon as it is marked as sent
            while (!sent.IsCancellationRequested) removed += await RemoveSentAsync(DateTime.UtcNow.AddDays(1));
        }, TestContext.Current.CancellationToken);

        while (await WaitingAsync() > 0) await DispatchAsync(publisher, batchSize: 1);
        await sent.CancelAsync();
        await removals;
        removed += await RemoveSentAsync(DateTime.UtcNow.AddDays(1));

        Assert.Equal(motorcycles, MotorcyclesOf(publisher));
        Assert.Equal(12, removed);
    }

    [Fact]
    public async Task A_removal_works_while_a_dispatcher_holds_its_transaction_and_the_line_is_the_same()
    {
        await StoreNamedAsync("sent long ago", Noon.AddDays(-30));
        await StoreAsync(Noon, attempts: 2);
        var before = await ReadLineAsync();

        Assert.True(await WithPendingAsync(1, async _ => Assert.Equal(1,
            await RemoveSentAsync(Noon).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken))));

        Assert.Equal(before, await ReadLineAsync());
        Assert.Equal(["Test"], await TypesAsync());
    }

    private static IEnumerable<Guid> MotorcyclesOf(RecordingPublisher publisher) =>
        publisher.Published.Cast<MotorcycleCreatedEvent>().Select(e => e.MotorcycleId);

    [Fact]
    public async Task Two_dispatchers_at_once_send_each_event_once_and_in_order()
    {
        var motorcycles = await RegisterAsync(12);
        var publisher = new RecordingPublisher(); // one record for both: the order of all that was published
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var dispatchers = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            await start.Task;
            while (await WaitingAsync() > 0) await DispatchAsync(publisher, batchSize: 1);
        })).ToList();
        start.SetResult();
        await Task.WhenAll(dispatchers);

        Assert.Equal(motorcycles, MotorcyclesOf(publisher));
        Assert.All(await api.OnDatabaseAsync(db => db.OutboxMessages.AsNoTracking().ToListAsync()), m => Assert.Equal(1, m.Attempts));
    }

    [Fact]
    public async Task The_events_of_a_dispatcher_that_died_are_sent_by_another()
    {
        var motorcycles = await RegisterAsync(3);
        var publisher = new RecordingPublisher();
        var dying = new PublisherThatHangs();

        var first = DispatchAsync(dying);
        await dying.Called.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        var whileTheFirstLives = await DispatchAsync(publisher);
        // The database ends the session of the first, as it does when the process or the machine of it goes away
        var ended = await api.OnDatabaseAsync(db => db.Database.SqlQueryRaw<bool>(
            """SELECT pg_terminate_backend(pid) AS "Value" FROM pg_locks WHERE locktype = 'advisory' AND granted""").ToListAsync());
        dying.GoOn();
        await Assert.ThrowsAnyAsync<Exception>(() => first);

        var afterItDied = await DispatchAsync(publisher);

        Assert.Equal([true], ended);
        Assert.Equal(0, whileTheFirstLives.Sent);
        Assert.Equal(3, afterItDied.Sent);
        Assert.Equal(motorcycles, MotorcyclesOf(publisher));
    }

    /// <summary>Holds the publication until told to go on.</summary>
    private sealed class PublisherThatHangs : IMessagePublisher
    {
        private readonly TaskCompletionSource _called = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _goOn = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Called => _called.Task;
        public void GoOn() => _goOn.TrySetResult();

        public Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent
        {
            _called.TrySetResult();
            return _goOn.Task;
        }
    }
}
