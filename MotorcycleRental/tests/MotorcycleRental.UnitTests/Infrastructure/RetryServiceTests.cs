using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Infrastructure.Services;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>
/// The retry tries again only what can pass on a second attempt. Its waits are asked of the clock, which here does
/// not wait.
/// </summary>
public class RetryServiceTests
{
    private readonly InstantDelays _clock = new();

    private RetryService Retry() => new(NullLogger<RetryService>.Instance, _clock);

    [Fact]
    public async Task A_passing_failure_and_then_a_success_is_tried_twice_and_succeeds()
    {
        var calls = 0;

        var result = await Retry().ExecuteAsync(() =>
        {
            calls++;
            return calls == 1 ? throw new TimeoutException("No answer in time") : Task.FromResult("stored");
        });

        Assert.Equal("stored", result);
        Assert.Equal(2, calls);
        Assert.Equal([TimeSpan.FromSeconds(1)], _clock.Waits);
    }

    [Fact]
    public async Task A_refusal_of_a_business_rule_is_tried_once_and_thrown_at_once()
    {
        var calls = 0;

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => Retry().ExecuteAsync(() =>
        {
            calls++;
            throw new BusinessRuleException("PLATE_EXISTS", "Plate already exists");
        }));

        Assert.Equal("Plate already exists", error.Message);
        Assert.Equal(1, calls);
        Assert.Empty(_clock.Waits);
    }

    [Fact]
    public async Task A_failure_that_keeps_passing_by_is_tried_three_times_and_then_thrown()
    {
        var calls = 0;

        await Assert.ThrowsAsync<TimeoutException>(() => Retry().ExecuteAsync(() =>
        {
            calls++;
            throw new TimeoutException("No answer in time");
        }));

        Assert.Equal(3, calls);
        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1)], _clock.Waits);
    }

    [Fact]
    public async Task An_error_of_the_program_is_tried_once_with_a_value()
    {
        var calls = 0;

        await Assert.ThrowsAsync<ArgumentException>(() => Retry().ExecuteAsync<int>(() =>
        {
            calls++;
            throw new ArgumentException("A value nobody can use");
        }));

        Assert.Equal(1, calls);
    }
}
