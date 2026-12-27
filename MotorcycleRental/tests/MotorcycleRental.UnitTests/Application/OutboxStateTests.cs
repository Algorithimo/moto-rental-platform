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
}
