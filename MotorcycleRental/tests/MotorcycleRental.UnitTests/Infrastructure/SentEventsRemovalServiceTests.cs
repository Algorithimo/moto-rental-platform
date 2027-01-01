using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Messaging;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Infrastructure;

public class SentEventsRemovalServiceTests : IDisposable
{
    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly InstantDelays _clock = new();

    private void Events(int count, bool sent)
    {
        for (var i = 0; i < count; i++)
        {
            var message = new MotorcycleCreatedEvent(Guid.NewGuid(), $"MOTO-{i:000}", 2024, "Model A", "ABC1D23").ToOutboxMessage();
            if (sent) message.MarkAsSent(DateTime.UtcNow.AddDays(-30));
            _unitOfWork.Outbox.Items.Add(message);
        }
    }

    private ServiceProvider Services() => new ServiceCollection()
        .AddLogging()
        .AddSingleton<IUnitOfWork>(_unitOfWork)
        .BuildServiceProvider();

    private SentEventsRemovalService Service(IServiceProvider services, OutboxSettings? settings = null) => new(
        services.GetRequiredService<IServiceScopeFactory>(), settings ?? new OutboxSettings(), _clock,
        NullLogger<SentEventsRemovalService>.Instance);

    /// <summary>Runs the service until it tried that many removals: what each removed, and the waits before it.</summary>
    private async Task<List<(int Removed, TimeSpan[] Waits)>> RunUntilAsync(int rounds, OutboxSettings? settings = null)
    {
        var made = new List<(int, TimeSpan[])>();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _unitOfWork.Outbox.OnRemoval = removed =>
        {
            if (made.Count == rounds) return;
            lock (_clock.Waits) made.Add((removed, [.. _clock.Waits]));
            if (made.Count == rounds) done.SetResult();
        };
        await using var services = Services();
        using var service = Service(services, settings);
        await service.StartAsync(TestContext.Current.CancellationToken);
        await done.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        await service.StopAsync(TestContext.Current.CancellationToken);
        return made;
    }

    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    [Fact]
    public async Task A_full_round_is_followed_at_once_by_another_and_the_last_by_an_hour()
    {
        Events(501, sent: true);

        var rounds = await RunUntilAsync(3);

        Assert.Equal([500, 1, 0], rounds.Select(r => r.Removed));
        Assert.Empty(rounds[1].Waits);
        Assert.Equal([Hour], rounds[2].Waits);
    }

    [Fact]
    public async Task Only_the_events_sent_longer_ago_than_the_setting_are_removed()
    {
        Events(2, sent: false);
        var (older, newer) = (_unitOfWork.Outbox.Items[0], _unitOfWork.Outbox.Items[1]);
        older.MarkAsSent(DateTime.UtcNow.AddDays(-3));
        newer.MarkAsSent(DateTime.UtcNow.AddDays(-1));

        // two days, and not the default of seven, under which both would stay
        await RunUntilAsync(1, new OutboxSettings { RemoveSentAfter = TimeSpan.FromDays(2) });

        Assert.Equal([newer], _unitOfWork.Outbox.Items);
    }

    [Fact]
    public async Task A_removal_that_fails_is_tried_again_an_hour_later_and_removes()
    {
        Events(2, sent: true);
        _unitOfWork.Outbox.NextRemovalsFailWith.Enqueue(new TimeoutException("The database did not answer"));

        var rounds = await RunUntilAsync(2);

        Assert.Equal([0, 2], rounds.Select(r => r.Removed));
        Assert.Equal([Hour], rounds[1].Waits);
        Assert.Empty(_unitOfWork.Outbox.Items);
    }

    [Fact]
    public async Task While_every_removal_fails_the_events_are_sent()
    {
        Events(3, sent: false);
        for (var i = 0; i < 10_000; i++) _unitOfWork.Outbox.NextRemovalsFailWith.Enqueue(new TimeoutException("No removal"));
        var publisher = new CountingPublisher(3);
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IUnitOfWork>(_unitOfWork)
            .AddSingleton<IMessagePublisher>(publisher)
            .AddSingleton<TimeProvider>(_clock)
            .AddSingleton(new OutboxSettings())
            .AddScoped<OutboxDispatcher>()
            .BuildServiceProvider();
        using var removal = Service(services);
        using var dispatcher = new OutboxDispatcherService(services.GetRequiredService<IServiceScopeFactory>(), new OutboxSettings(),
            _clock, NullLogger<OutboxDispatcherService>.Instance);

        await removal.StartAsync(TestContext.Current.CancellationToken);
        await dispatcher.StartAsync(TestContext.Current.CancellationToken);
        await publisher.AllSent.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        await dispatcher.StopAsync(TestContext.Current.CancellationToken);
        await removal.StopAsync(TestContext.Current.CancellationToken);
    }

    private sealed class CountingPublisher(int expected) : IMessagePublisher
    {
        private readonly TaskCompletionSource _all = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _sent;

        public Task AllSent => _all.Task;

        public Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent
        {
            if (++_sent == expected) _all.SetResult();
            return Task.CompletedTask;
        }
    }
}
