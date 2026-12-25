using MotorcycleRental.Application.Outbox;

namespace MotorcycleRental.UnitTests.Application;

public class OutboxSettingsTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(6, 32)]
    [InlineData(7, 60)]
    [InlineData(100_000, 60)]
    public void The_wait_doubles_at_each_failure_up_to_the_ceiling(int failures, int seconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(seconds), new OutboxSettings().WaitAfter(failures));
    }
}
