using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>The state of the outbox, read from the repository and measured with the clock.</summary>
public class OutboxStateReaderTests
{
    private static readonly FixedClock Now = FixedClock.On(2030, 6, 10);

    private static OutboxMessage HappenedMinutesAgo(int minutes) =>
        new(Guid.NewGuid(), "Test", "{}", Now.GetUtcNow().UtcDateTime.AddMinutes(-minutes));

    [Fact]
    public async Task The_age_and_the_attempts_are_the_ones_of_the_first_waiting_event_of_the_line()
    {
        var unitOfWork = new FakeUnitOfWork();
        var sent = HappenedMinutesAgo(60);
        sent.MarkAsSent(Now.GetUtcNow().UtcDateTime);
        var first = HappenedMinutesAgo(2);
        first.MarkAsFailed("Something: went wrong");
        unitOfWork.Outbox.Items.AddRange([sent, first, HappenedMinutesAgo(10)]);

        var state = await new OutboxStateReader(unitOfWork, Now).ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new OutboxState(2, TimeSpan.FromMinutes(2), 1), state);
    }
}
