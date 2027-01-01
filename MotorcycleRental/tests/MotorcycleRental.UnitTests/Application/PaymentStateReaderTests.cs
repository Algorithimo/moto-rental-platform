using MotorcycleRental.Application.Payments;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>The state of the charges, read from the repository and measured with the clock.</summary>
public class PaymentStateReaderTests
{
    private static readonly FixedClock Now = FixedClock.On(2030, 6, 10);

    private static Task<PaymentState> ReadAsync(PaymentLine line)
    {
        var unitOfWork = new FakeUnitOfWork();
        unitOfWork.Payments.Line = line;
        return new PaymentStateReader(unitOfWork, Now).ReadAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_age_is_the_one_of_the_oldest_charge_never_accepted()
    {
        var state = await ReadAsync(new PaymentLine(2, Now.GetUtcNow().UtcDateTime.AddSeconds(-95), 5, 1, 4, Now.GetUtcNow().UtcDateTime.AddSeconds(-30)));

        Assert.Equal(new PaymentState(2, TimeSpan.FromSeconds(95), 5, 1, 4, TimeSpan.FromSeconds(30)), state);
    }

    [Fact]
    public async Task With_no_charge_waiting_the_age_is_zero()
    {
        Assert.Equal(new PaymentState(0, TimeSpan.Zero, 0, 3, 0, TimeSpan.Zero), await ReadAsync(new PaymentLine(0, null, 0, 3, 0, null)));
    }
}
