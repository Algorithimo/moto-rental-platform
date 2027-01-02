using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.LiveUpdates;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>One round of the live channel (#69): since when it reads, what it tells, and when it removes.</summary>
public sealed class LiveChangeRoundTests : IDisposable
{
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Screens _screens = new();
    private readonly RecordingLogger<LiveChangeRound> _log = new();
    private readonly LiveChangeRound _round;

    public LiveChangeRoundTests() => _round = Round(new LiveUpdatesSettings());

    public void Dispose() => _unitOfWork.Dispose();

    private FakeLiveChanges Table => _unitOfWork.LiveChanges;

    private LiveChangeRound Round(LiveUpdatesSettings settings) => new(_screens, settings, _log);

    /// <summary>With a limit, so a round that waits for a screen is a red test and not a suite that never ends.</summary>
    private Task RunAsync(LiveChangeRound? round = null) => (round ?? _round).RunAsync(_unitOfWork, TestContext.Current.CancellationToken)
        .WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

    /// <summary>A change stored that long before the time of the database.</summary>
    private LiveChange Stored(double secondsAgo = 0)
    {
        var change = new LiveChange(LiveChangeKind.Notification, Guid.NewGuid()) { CreatedAt = Table.Now.AddSeconds(-secondsAgo) };
        Table.Items.Add(change);
        return change;
    }

    private void Passes(double seconds) => Table.Now = Table.Now.AddSeconds(seconds);

    [Fact]
    public async Task The_first_round_starts_a_minute_before_now_and_each_next_one_a_minute_before_the_last()
    {
        var start = Table.Now;
        Stored(secondsAgo: 61);
        var change = Stored(secondsAgo: 60);

        await RunAsync();
        Passes(5);
        await RunAsync();
        await RunAsync();

        Assert.Equal([change], _screens.Told);
        Assert.Equal([start.AddSeconds(-60), start.AddSeconds(-60), start.AddSeconds(-55)], Table.ReadSince);
    }

    [Fact]
    public async Task Changes_are_told_once_and_in_order_however_many_rounds_read_them()
    {
        var (second, first) = (Stored(secondsAgo: 1), Stored(secondsAgo: 2));

        for (var i = 0; i < 200; i++)
        {
            await RunAsync();
            Passes(1);
        }

        Assert.Equal([first, second], _screens.Told);
    }

    /// <summary>The next reading starts exactly at the last moment this one could have forgotten.</summary>
    [Fact]
    public async Task A_change_at_the_edge_of_what_is_read_again_is_not_told_twice()
    {
        var change = Stored();
        await RunAsync();
        Passes(60);
        await RunAsync();
        await RunAsync();

        Assert.Equal([change], _screens.Told);
    }

    [Fact]
    public async Task A_change_committed_late_with_an_older_time_is_told_in_the_next_round()
    {
        var first = Stored();
        await RunAsync();
        Passes(1);
        var late = Stored(secondsAgo: 50);

        await RunAsync();

        Assert.Equal([first, late], _screens.Told);
    }

    [Fact]
    public async Task A_round_that_fails_is_a_warning_and_the_next_starts_where_it_would_have()
    {
        await RunAsync();
        var last = Table.Now;
        Table.BeforeAReading = _ => throw new TimeoutException("The database did not answer");
        Passes(90);
        var missed = Stored(secondsAgo: 89);
        await RunAsync();
        Assert.Empty(_screens.Told);

        Table.BeforeAReading = _ => Task.CompletedTask;
        await RunAsync();

        Assert.Equal([missed], _screens.Told);
        Assert.Equal(last.AddSeconds(-60), Table.ReadSince[^1]);
        Assert.Equal(LogLevel.Warning, Assert.Single(_log.Entries).Level);
    }

    [Fact]
    public async Task A_reading_that_does_not_end_is_given_up_at_its_limit()
    {
        Table.BeforeAReading = stop => Task.Delay(Timeout.Infinite, stop);

        await RunAsync(Round(new LiveUpdatesSettings { RoundTimeout = TimeSpan.FromMilliseconds(50) }))
            .WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        Assert.Equal(LogLevel.Warning, Assert.Single(_log.Entries).Level);
    }

    [Fact]
    public async Task When_the_API_stops_the_round_ends_and_says_nothing()
    {
        using var stopping = new CancellationTokenSource();
        Table.BeforeAReading = stop => { stopping.Cancel(); return Task.Delay(Timeout.Infinite, stop); };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _round.RunAsync(_unitOfWork, stopping.Token));

        Assert.Empty(_log.Entries);
    }

    /// <summary>Who connects after that has read the state: the minute before now is enough, and it may repeat a hint.</summary>
    [Fact]
    public async Task After_nobody_was_connected_it_starts_again_from_a_minute_before_now()
    {
        var change = Stored();
        await RunAsync();
        Passes(30);
        _round.StartAgain();
        await RunAsync();
        Passes(3600);
        _round.StartAgain();
        await RunAsync();

        Assert.Equal([change, change], _screens.Told);
        Assert.Equal(Table.Now.AddSeconds(-60), Table.ReadSince[^1]);
        Assert.Equal(3, Table.Removals.Count);
    }

    [Fact]
    public async Task A_screen_that_does_not_take_a_change_holds_neither_the_others_nor_the_next_round()
    {
        _screens.Takes = _ => new TaskCompletionSource().Task;
        var (first, second) = (Stored(secondsAgo: 2), Stored(secondsAgo: 1));

        await RunAsync();
        Passes(1);
        var third = Stored();
        await RunAsync();

        Assert.Equal([first, second, third], _screens.Told);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_change_that_could_not_be_told_is_a_warning_without_the_person_and_the_others_are_told(bool atOnce)
    {
        var sent = new TaskCompletionSource();
        _screens.Takes = _ => atOnce ? throw new InvalidOperationException("The connection was lost") : sent.Task;
        var payment = new LiveChange(LiveChangeKind.Payment, Guid.NewGuid(), PaymentStatus.Paid, subject: "a-person") { CreatedAt = Table.Now.AddSeconds(-1) };
        Table.Items.Add(payment);
        var other = Stored();

        await RunAsync();
        if (!atOnce) sent.SetException(new InvalidOperationException("The connection was lost"));

        Assert.Equal([payment, other], _screens.Told);
        // a failure that comes later is told by who was waiting for it, a moment after
        for (var i = 0; i < 500 && _log.Entries.Count < 2; i++) await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.Equal(2, _log.Entries.Count);
        Assert.All(_log.Entries, e => Assert.Equal(LogLevel.Warning, e.Level));
        Assert.DoesNotContain(_log.Lines, line => line.Contains("a-person"));
    }

    [Fact]
    public async Task Old_changes_are_removed_in_the_first_round_and_then_once_a_minute()
    {
        var start = Table.Now;
        for (var i = 0; i < 121; i++)
        {
            await RunAsync();
            Passes(1);
        }

        Assert.Equal([start, start.AddSeconds(60), start.AddSeconds(120)], Table.Removals.Select(r => r.At));
        Assert.All(Table.Removals, r => Assert.Equal(TimeSpan.FromHours(1), r.Age));
    }

    [Fact]
    public async Task After_a_full_part_the_next_round_removes_another()
    {
        var parts = new Queue<int>([0, 1]);
        Table.Removal = (max, _) => Task.FromResult(max - parts.Dequeue());

        for (var i = 0; i < 3; i++)
        {
            await RunAsync();
            Passes(1);
        }

        Assert.Equal(2, Table.Removals.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_removal_that_fails_or_does_not_end_changes_nothing_of_what_is_told_and_is_tried_a_minute_later(bool fails)
    {
        Table.Removal = async (_, stop) =>
        {
            if (!fails) await Task.Delay(Timeout.Infinite, stop);
            throw new TimeoutException("The database did not answer");
        };
        var round = Round(new LiveUpdatesSettings { RoundTimeout = TimeSpan.FromMilliseconds(50) });
        var first = Stored();

        await RunAsync(round).WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        Assert.Equal(LogLevel.Warning, Assert.Single(_log.Entries).Level);
        Passes(1);
        var second = Stored();
        await RunAsync(round);
        Assert.Single(Table.Removals);
        Passes(59);
        await RunAsync(round).WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        Assert.Equal([first, second], _screens.Told);
        Assert.Equal(2, Table.Removals.Count);
    }

    private sealed class Screens : ILiveChannel
    {
        public List<LiveChange> Told { get; } = [];

        public Func<LiveChange, Task> Takes { get; set; } = _ => Task.CompletedTask;

        public Task TellAsync(LiveChange change)
        {
            Told.Add(change);
            return Takes(change);
        }
    }
}
