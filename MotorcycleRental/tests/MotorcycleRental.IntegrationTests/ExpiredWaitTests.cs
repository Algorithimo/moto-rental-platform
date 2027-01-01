using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;
using Xunit.Sdk;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What a wait that expires says, so that a red of the pipeline explains itself. No container is needed.</summary>
public class ExpiredWaitTests
{
    private static async Task<string> MessageOfAnExpiredWaitAsync(Func<string> seen) =>
        (await Assert.ThrowsAnyAsync<XunitException>(() =>
            Eventually.TrueAsync(() => Task.FromResult(false), "the door open", timeoutSeconds: 0, seen))).Message;

    [Fact]
    public async Task A_wait_that_expires_says_what_was_seen()
    {
        var message = await MessageOfAnExpiredWaitAsync(() => "the door was shut");

        Assert.Equal("Not true after 0 s: the door open" + Environment.NewLine + "the door was shut", message);
    }

    [Fact]
    public async Task A_wait_that_expires_keeps_its_sentence_when_what_was_seen_cannot_be_read()
    {
        var message = await MessageOfAnExpiredWaitAsync(() => throw new TimeoutException("the broker of suite@127.0.0.1"));

        Assert.Equal("Not true after 0 s: the door open" + Environment.NewLine + "What was seen could not be read: TimeoutException", message);
    }

    [Fact]
    public async Task The_probe_tells_how_many_times_each_event_failed_and_in_which_order()
    {
        var (first, second) = (AnEvent(), AnEvent());
        var probe = new HandlerProbe();
        var handler = probe.Around(new FailsThreeTimes());

        foreach (var motorcycleCreated in new[] { first, second, first })
        {
            await Assert.ThrowsAsync<NpgsqlException>(() => handler.HandleAsync(motorcycleCreated));
        }
        await handler.HandleAsync(first);

        const string times = @"  \d+\.\d to \d+\.\d  NpgsqlException";
        Assert.Collection(probe.Tell([first, second]).Split(Environment.NewLine),
            line => Assert.StartsWith("Attempts that failed or did not end", line),
            line => Assert.Matches($"^  event 1{times}$", line),
            line => Assert.Matches($"^  event 2{times}$", line),
            line => Assert.Matches($"^  event 1{times}$", line),
            line => Assert.Equal("Failures by event: 1: 2, 2: 1", line));
        Assert.Equal((true, false), (probe.Handled(first), probe.Handled(second)));
    }

    private static MotorcycleCreatedEvent AnEvent() => new(Guid.NewGuid(), "MOTO-WAIT", 2024, "Model A", "WAI1A23");

    private sealed class FailsThreeTimes : IMotorcycleCreatedHandler
    {
        private int _calls;

        public Task<NotificationOutcome> HandleAsync(MotorcycleCreatedEvent motorcycleCreated) =>
            ++_calls <= 3 ? throw new NpgsqlException("out") : Task.FromResult(default(NotificationOutcome));
    }
}
