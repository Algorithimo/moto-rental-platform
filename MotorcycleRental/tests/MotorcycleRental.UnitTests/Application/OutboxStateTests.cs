using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>How late the outbox is, from what it holds and the clock.</summary>
public class OutboxStateTests
{
    private static readonly FixedClock Now = FixedClock.On(2030, 6, 10);

    [Fact]
    public void With_no_waiting_event_the_count_the_age_and_the_attempts_are_zero()
    {
        var state = OutboxState.From(OutboxLine.Empty, Now);

        Assert.Equal(new OutboxState(0, TimeSpan.Zero, 0), state);
    }

    private static DateTime SecondsBeforeNow(double seconds) => Now.GetUtcNow().UtcDateTime.AddSeconds(-seconds);

    [Fact]
    public void The_age_is_the_time_since_the_first_event_of_the_line_and_the_attempts_are_its_own()
    {
        var state = OutboxState.From(new OutboxLine(3, SecondsBeforeNow(90.5), 7), Now);

        Assert.Equal(new OutboxState(3, TimeSpan.FromSeconds(90.5), 7), state);
    }

    [Fact]
    public void A_clock_a_little_behind_the_one_that_wrote_the_event_gives_zero_and_never_a_negative_age()
    {
        var state = OutboxState.From(new OutboxLine(1, SecondsBeforeNow(-2), 0), Now);

        Assert.Equal(new OutboxState(1, TimeSpan.Zero, 0), state);
    }
}
