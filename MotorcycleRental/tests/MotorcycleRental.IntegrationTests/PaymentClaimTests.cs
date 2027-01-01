using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// How the workers share the charges and what each answer writes, on the real database: each test calls the repository
/// as a worker does, with a context of its own for each call (S15, S17, S18, S21 to S23 of the plan of #320).
/// </summary>
[Collection(ApiCollection.Name)]
public class PaymentClaimTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly DateTime Now = new(2030, 6, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EndOfTheClaim = Now.AddSeconds(15);

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task<IReadOnlyList<ClaimedCharge>> ClaimAsync(DateTime now, int max = 10) =>
        api.OnDatabaseAsync(db => new PaymentRepository(db).ClaimDueAsync(now, now.AddSeconds(15), max, TestContext.Current.CancellationToken));

    private Task<bool> RecordAsync(Func<IPaymentRepository, Task> record) => api.OnDatabaseAsync(async db =>
    {
        await record(new PaymentRepository(db));
        return true;
    });

    [Fact]
    public async Task Only_the_charges_that_are_due_are_claimed_oldest_first_and_the_claim_counts_the_attempt()
    {
        var rentals = await api.StoreChargesAsync(Now, Now.AddMinutes(-1), Now.AddMinutes(-3), Now.AddMinutes(-2), Now.AddSeconds(1), Now.AddDays(-1));
        await api.OnDatabaseAsync(db => db.Payments.Where(p => p.RentalId == rentals[5])
            .ExecuteUpdateAsync(p => p.SetProperty(x => x.Status, PaymentStatus.Refused)));

        var oldest = await ClaimAsync(Now, max: 3);

        // the order of the rows of a claim is not promised
        Assert.Equal(rentals[1..4].Order(), oldest.Select(c => c.RentalId).Order());
        Assert.All(oldest, c => Assert.Equal((21000L, 1, EndOfTheClaim), (c.AmountInCents, c.Attempts, c.ClaimedUntil)));
        var stored = await api.PaymentOfAsync(rentals[1]);
        Assert.Equal((1, EndOfTheClaim, PaymentStatus.Waiting), (stored.Attempts, stored.NextAttemptAt, stored.Status));
        Assert.Equal(rentals[0], Assert.Single(await ClaimAsync(Now)).RentalId);
        Assert.Equal((0, Now.AddSeconds(1)), ((await api.PaymentOfAsync(rentals[4])).Attempts, (await api.PaymentOfAsync(rentals[4])).NextAttemptAt));
    }

    [Fact]
    public async Task A_claimed_charge_is_not_claimed_again_before_its_claim_ends()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(Now));
        Assert.Single(await ClaimAsync(Now));

        Assert.Empty(await ClaimAsync(EndOfTheClaim.AddMilliseconds(-1)));

        var again = Assert.Single(await ClaimAsync(EndOfTheClaim));
        Assert.Equal((rental, 2), (again.RentalId, again.Attempts));
    }

    [Fact]
    public async Task Two_claims_together_take_different_charges_and_neither_waits()
    {
        var rentals = await api.StoreChargesAsync(Now.AddMinutes(-1), Now);
        await using (await HeldTransaction.StartAsync(api, db =>
            new PaymentRepository(db).ClaimDueAsync(Now, EndOfTheClaim, 1, TestContext.Current.CancellationToken)))
        {
            var second = await ClaimAsync(Now).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.Equal(rentals[1], Assert.Single(second).RentalId);
        }

        await api.ResetAsync();
        rentals = await api.StoreChargesAsync([.. Enumerable.Repeat(Now, 20)]);

        var both = await Together.RunAsync(Enumerable.Repeat(() => ClaimAsync(Now), 2));
        var rest = await ClaimAsync(Now, max: 20);

        Assert.Equal(rentals.Order(), both.SelectMany(c => c).Concat(rest).Select(c => c.RentalId).Order());
    }

    [Fact]
    public async Task A_failure_recorded_after_another_claim_changes_nothing()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(Now));
        var slow = Assert.Single(await ClaimAsync(Now));
        var later = Assert.Single(await ClaimAsync(EndOfTheClaim));
        await RecordAsync(p => p.RecordAcceptedAsync(later, EndOfTheClaim, EndOfTheClaim.AddHours(1)));

        await RecordAsync(p => p.RecordFailedAsync(slow, "answered 503", Now.AddSeconds(20)));

        var stored = await api.PaymentOfAsync(rental);
        Assert.Equal((0, (string?)null, EndOfTheClaim.AddHours(1), EndOfTheClaim), (stored.Attempts, stored.LastError, stored.NextAttemptAt, stored.AcceptedAt));

        // The failure of whoever holds the claim is written
        var again = Assert.Single(await ClaimAsync(EndOfTheClaim.AddHours(1)));
        await RecordAsync(p => p.RecordFailedAsync(again, "answered 503", EndOfTheClaim.AddHours(2)));
        stored = await api.PaymentOfAsync(rental);
        Assert.Equal((1, "answered 503", EndOfTheClaim.AddHours(2), EndOfTheClaim), (stored.Attempts, stored.LastError, stored.NextAttemptAt, stored.AcceptedAt));
    }

    [Fact]
    public async Task What_is_recorded_never_brings_the_state_back()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(Now));
        var claim = Assert.Single(await ClaimAsync(Now));
        await RecordAsync(p => p.RecordRefusedAsync(claim, "answered 422"));
        var refused = await api.PaymentOfAsync(rental);
        Assert.Equal((PaymentStatus.Refused, "answered 422"), (refused.Status, refused.LastError));

        await RecordAsync(p => p.RecordAcceptedAsync(claim, Now, Now.AddHours(1)));
        await RecordAsync(p => p.RecordFailedAsync(claim, "answered 503", Now.AddHours(1)));
        await RecordAsync(p => p.RecordRefusedAsync(claim, "another"));

        var stored = await api.PaymentOfAsync(rental);
        Assert.Equal((PaymentStatus.Refused, "answered 422", EndOfTheClaim, (DateTime?)null, 1),
            (stored.Status, stored.LastError, stored.NextAttemptAt, stored.AcceptedAt, stored.Attempts));
    }
}
