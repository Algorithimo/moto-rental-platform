using MotorcycleRental.PaymentSimulator;

namespace MotorcycleRental.UnitTests.PaymentSimulator;

public class ChargesTests
{
    private readonly Charges _charges = new();
    private readonly Guid _rental = Guid.NewGuid();

    private ChargeOutcome Ask(long amountInCents, bool refuse = false) => _charges.Ask(_rental, amountInCents, refuse, out _);

    [Fact]
    public void The_same_charge_again_is_the_same_charge()
    {
        Assert.Equal(ChargeOutcome.Created, _charges.Ask(_rental, 21000, refuse: false, out var toSend));
        Assert.Equal((_rental, 21000), (toSend!.RentalId, toSend.AmountInCents));

        Assert.Equal(ChargeOutcome.Repeated, _charges.Ask(_rental, 21000, refuse: false, out var again));
        Assert.Null(again);
        Assert.Equal(ChargeOutcome.Created, _charges.Ask(Guid.NewGuid(), 21000, refuse: false, out _));
    }

    [Fact]
    public void Another_amount_for_the_same_rental_is_refused_and_the_first_is_kept()
    {
        Ask(21000);

        Assert.Equal(ChargeOutcome.AnotherAmount, _charges.Ask(_rental, 21001, refuse: false, out var toSend));
        Assert.Null(toSend);
        Assert.Equal(ChargeOutcome.Repeated, Ask(21000));
    }
}
