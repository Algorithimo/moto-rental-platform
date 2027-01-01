using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Messaging;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>The loop that sends the waiting events: how long it waits, and that nothing stops it.</summary>
public class OutboxDispatcherServiceTests : IDisposable
{
    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly PublisherThatFailsAtFirst _publisher = new();
    private readonly InstantDelays _clock = new();

    private void EventsAreWaiting(int count)
    {
        for (var i = 1; i <= count; i++)
            _unitOfWork.Outbox.Items.Add(new MotorcycleCreatedEvent(Guid.NewGuid(), $"MOTO-{i:000}", 2024, "Model A", $"ABC1D{i:00}").ToOutboxMessage());
    }

    /// <summary>Runs the loop until the publisher sent this many events, and tells the waits asked before the last of them.</summary>
    private async Task<TimeSpan[]> WaitsUntilSentAsync(int count, OutboxSettings settings)
    {
        TimeSpan[] waits = [];
        var allSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _publisher.OnSent = sent =>
        {
            if (sent != count) return;
            lock (_clock.Waits) waits = [.. _clock.Waits];
            allSent.SetResult();
        };
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<TimeProvider>(_clock)
            .AddSingleton<IUnitOfWork>(_unitOfWork)
            .AddSingleton<IMessagePublisher>(_publisher)
            .AddSingleton(settings)
            .AddScoped<OutboxDispatcher>()
            .BuildServiceProvider();
        using var service = new OutboxDispatcherService(services.GetRequiredService<IServiceScopeFactory>(), settings, _clock,
            NullLogger<OutboxDispatcherService>.Instance);

        await service.StartAsync(TestContext.Current.CancellationToken);
        await allSent.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        await service.StopAsync(TestContext.Current.CancellationToken);
        return waits;
    }

    private static TimeSpan[] Seconds(params int[] seconds) => [.. seconds.Select(s => TimeSpan.FromSeconds(s))];

    [Fact]
    public async Task While_the_broker_fails_each_wait_is_longer_up_to_the_ceiling_and_the_event_is_sent_in_the_end()
    {
        EventsAreWaiting(1);
        _publisher.FailuresLeft = 6;

        var waits = await WaitsUntilSentAsync(1, new OutboxSettings { MaxRetryDelay = TimeSpan.FromSeconds(10) });

        Assert.Equal(Seconds(1, 2, 4, 8, 10, 10), waits);
        Assert.Equal(7, _unitOfWork.Outbox.Items.Single().Attempts);
    }

    [Fact]
    public async Task While_the_database_fails_the_loop_goes_on_and_after_it_answers_the_event_is_sent()
    {
        EventsAreWaiting(1);
        for (var i = 0; i < 3; i++) _unitOfWork.Outbox.NextReadsFailWith.Enqueue(new TimeoutException("The database did not answer"));

        var waits = await WaitsUntilSentAsync(1, new OutboxSettings());

        Assert.Equal(Seconds(1, 2, 4), waits);
    }

    [Fact]
    public async Task While_the_batches_are_full_the_next_one_is_sent_without_waiting()
    {
        EventsAreWaiting(5);

        var waits = await WaitsUntilSentAsync(5, new OutboxSettings { BatchSize = 2 });

        Assert.Empty(waits);
    }

    private sealed class PublisherThatFailsAtFirst : IMessagePublisher
    {
        private int _sent;

        public int FailuresLeft { get; set; }
        public Action<int> OnSent { get; set; } = _ => { };

        public Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent
        {
            if (FailuresLeft-- > 0) return Task.FromException(new TimeoutException("The broker did not answer"));
            OnSent(++_sent);
            return Task.CompletedTask;
        }
    }
}
