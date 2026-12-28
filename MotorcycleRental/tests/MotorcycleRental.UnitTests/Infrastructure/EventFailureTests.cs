using System.Text.Json;
using MotorcycleRental.Infrastructure.Messaging;
using Npgsql;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>What the consumer does with an event that it could not handle, and how long it waits.</summary>
public class EventFailureTests
{
    private static readonly Exception DatabaseOut = new NpgsqlException("Dropped", new TimeoutException());
    private static readonly Exception Unreadable = new JsonException("Not an event");

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(int.MaxValue)]
    public void A_failure_that_can_pass_keeps_the_event_in_the_queue_at_any_attempt(int attempt)
    {
        Assert.Equal(AfterFailure.KeepInTheQueue, EventFailure.Decide(DatabaseOut, attempt));
    }

    [Theory]
    [InlineData(1, AfterFailure.TryAgain)]
    [InlineData(2, AfterFailure.TryAgain)]
    [InlineData(3, AfterFailure.SetAside)]
    public void Any_other_failure_is_tried_three_times_and_then_set_aside(int attempt, AfterFailure expected)
    {
        Assert.Equal(expected, EventFailure.Decide(Unreadable, attempt));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(6, 32)]
    [InlineData(7, 60)]
    [InlineData(int.MaxValue, 60)]
    public void Each_wait_doubles_up_to_one_minute_and_stays_there(int failures, int seconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(seconds), EventFailure.WaitAfter(failures));
    }
}
