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

    [Fact]
    public void A_refused_charge_stays_refused_after_the_mode_changed()
    {
        Assert.Equal(ChargeOutcome.Refused, _charges.Ask(_rental, 21000, refuse: true, out var toSend));
        Assert.Null(toSend);

        Assert.Equal(ChargeOutcome.Refused, _charges.Ask(_rental, 21000, refuse: false, out toSend));
        Assert.Null(toSend);
        Assert.Equal(ChargeOutcome.Refused, Ask(21001));
    }

    [Fact]
    public void A_charge_already_accepted_is_not_refused_by_the_mode()
    {
        Ask(21000);

        Assert.Equal(ChargeOutcome.Repeated, Ask(21000, refuse: true));
        Assert.Equal(ChargeOutcome.AnotherAmount, Ask(21001, refuse: true));
    }

    [Fact]
    public async Task One_charge_asked_many_times_at_the_same_moment_is_created_once()
    {
        for (var round = 0; round < 200; round++)
        {
            var rental = Guid.NewGuid();
            var answers = await TogetherAsync(_ => (Outcome: _charges.Ask(rental, 21000, refuse: false, out var toSend), Sent: toSend is not null));

            Assert.Single(answers, a => a == (ChargeOutcome.Created, true));
            Assert.Equal(answers.Length - 1, answers.Count(a => a == (ChargeOutcome.Repeated, false)));
        }
    }

    [Fact]
    public async Task Two_amounts_at_the_same_moment_keep_one()
    {
        for (var round = 0; round < 200; round++)
        {
            var rental = Guid.NewGuid();
            var answers = await TogetherAsync(n => (Amount: n % 2, Outcome: _charges.Ask(rental, n % 2, refuse: false, out var toSend)));

            var kept = Assert.Single(answers, a => a.Outcome == ChargeOutcome.Created).Amount;
            Assert.All(answers, a => Assert.Equal(a.Amount != kept, a.Outcome == ChargeOutcome.AnotherAmount));
        }
    }

    /// <summary>Eight threads that start at the same moment.</summary>
    private static async Task<T[]> TogetherAsync<T>(Func<int, T> ask)
    {
        using var gate = new Barrier(8);
        return await Task.WhenAll(Enumerable.Range(0, 8).Select(n => Task.Factory.StartNew(
            () => { gate.SignalAndWait(); return ask(n); }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)));
    }
}
