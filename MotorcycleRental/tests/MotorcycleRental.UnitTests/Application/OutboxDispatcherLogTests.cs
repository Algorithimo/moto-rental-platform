using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>What a round of the dispatcher writes about the delay of the outbox.</summary>
public class OutboxDispatcherLogTests : IDisposable
{
    private static readonly FixedClock Now = FixedClock.On(2030, 6, 10);

    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly RecordingLogger _log = new();

    private Task<DispatchResult> RoundAsync(IMessagePublisher publisher) =>
        new OutboxDispatcher(_unitOfWork, publisher, new OutboxSettings(), Now, _log)
            .DispatchAsync(TestContext.Current.CancellationToken);

    private void Waiting(double secondsAgo, int attempts = 0)
    {
        var message = (new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-001", 2024, "Model A", "ABC1D23")
        { OccurredAt = Now.GetUtcNow().UtcDateTime.AddSeconds(-secondsAgo) }).ToOutboxMessage();
        for (var i = 0; i < attempts; i++) message.MarkAsFailed("Something: went wrong");
        _unitOfWork.Outbox.Items.Add(message);
    }

    private IEnumerable<Line> AboutTheDelay => _log.Lines.Where(l => l.Values.ContainsKey("OldestAgeSeconds"));

    [Fact]
    public async Task A_round_writes_the_age_and_the_attempts_of_the_oldest_event_once_and_before_sending()
    {
        Waiting(secondsAgo: 90.9, attempts: 3);
        Waiting(secondsAgo: 5);
        var written = new List<int>();

        await RoundAsync(new Publisher(() => written.Add(AboutTheDelay.Count())));

        var line = Assert.Single(AboutTheDelay);
        Assert.Equal(LogLevel.Information, line.Level);
        Assert.Equal((90L, 3), ((long)line.Values["OldestAgeSeconds"]!, (int)line.Values["OldestAttempts"]!));
        // the two, and nothing of the event
        Assert.Equal(["OldestAgeSeconds", "OldestAttempts"], line.Values.Keys.Where(k => k != "{OriginalFormat}"));
        Assert.Equal([1, 1], written);
    }

    [Fact]
    public async Task A_round_with_nothing_waiting_writes_nothing()
    {
        await RoundAsync(new Publisher(() => { }));

        Assert.Empty(_log.Lines);
    }

    private sealed class Publisher(Action publishing) : IMessagePublisher
    {
        public Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent
        {
            publishing();
            return Task.CompletedTask;
        }
    }

    private sealed record Line(LogLevel Level, IReadOnlyDictionary<string, object?> Values);

    private sealed class RecordingLogger : ILogger<OutboxDispatcher>
    {
        public List<Line> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(new Line(logLevel, ((IEnumerable<KeyValuePair<string, object?>>)state!).ToDictionary()));
    }
}
