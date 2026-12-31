using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The statement that pays, on the real database (D254). Each payment is of 210.00.</summary>
[Collection(ApiCollection.Name)]
public class PaymentConfirmationTests(ApiFixture api) : IAsyncLifetime
{
    private const long Due = 21000;
    private static readonly DateTime Now = new(2030, 6, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = Now.AddMinutes(1);

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task<PaymentConfirmation> ConfirmAsync(Guid rental, string eventId = "evt_a", long amount = Due, DateTime? at = null) =>
        api.OnDatabaseAsync(db => new PaymentRepository(db).ConfirmAsync(rental, amount, eventId, at ?? Now));

    private Task RecordAsync(Func<IPaymentRepository, Task> record) => api.OnDatabaseAsync(db => record(new PaymentRepository(db)));

    /// <summary>The whole row, so that a column nobody thought of is compared too.</summary>
    private Task<string> RowOfAsync(Guid rental) => api.OnDatabaseAsync(db => db.Database
        .SqlQuery<string>($"""SELECT to_jsonb(p)::text AS "Value" FROM "Payments" p WHERE "RentalId" = {rental}""")
        .SingleAsync(TestContext.Current.CancellationToken));

    [Fact]
    public async Task A_payment_that_waits_or_was_refused_becomes_paid_with_its_event_and_time()
    {
        var rentals = await api.StoreChargesAsync(Now, Now, Now);
        await RecordAsync(p => p.RecordRefusedAsync(new ClaimedCharge(rentals[1], Due, 1, Now), "answered 422"));

        foreach (var rental in rentals[..2])
        {
            Assert.Equal(new PaymentConfirmation(ConfirmationOutcome.PaidNow), await ConfirmAsync(rental));

            var stored = await api.PaymentOfAsync(rental);
            Assert.Equal((PaymentStatus.Paid, "evt_a", Now, Due), (stored.Status, stored.EventId, stored.ConfirmedAt, stored.AmountInCents));
        }

        // The one of another rental was not touched
        var other = await api.PaymentOfAsync(rentals[2]);
        Assert.Equal((PaymentStatus.Waiting, (string?)null, (DateTime?)null), (other.Status, other.EventId, other.ConfirmedAt));
    }

    [Fact]
    public async Task A_paid_payment_keeps_its_first_event()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(Now));
        await ConfirmAsync(rental);
        var row = await RowOfAsync(rental);

        Assert.Equal(new PaymentConfirmation(ConfirmationOutcome.AlreadyPaid, Due), await ConfirmAsync(rental, at: Later));
        Assert.Equal(new PaymentConfirmation(ConfirmationOutcome.AlreadyPaid, Due), await ConfirmAsync(rental, "evt_b", at: Later));
        Assert.Equal(new PaymentConfirmation(ConfirmationOutcome.AnotherAmount, Due), await ConfirmAsync(rental, "evt_c", Due - 1, Later));

        Assert.Contains("\"evt_a\"", row);
        Assert.Equal(row, await RowOfAsync(rental));
    }

    [Fact]
    public async Task Another_amount_or_an_unknown_rental_changes_nothing_and_says_which()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(Now));
        var row = await RowOfAsync(rental);

        foreach (var amount in new[] { Due - 1, Due + 1, 0, -Due, long.MaxValue })
        {
            Assert.Equal(new PaymentConfirmation(ConfirmationOutcome.AnotherAmount, Due), await ConfirmAsync(rental, amount: amount));
        }
        Assert.Equal(new PaymentConfirmation(ConfirmationOutcome.NoPayment), await ConfirmAsync(Guid.NewGuid()));

        Assert.Equal(row, await RowOfAsync(rental));
    }

    [Fact]
    public async Task What_the_worker_records_after_the_confirmation_changes_nothing()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(Now));
        Task<IReadOnlyList<ClaimedCharge>> ClaimAsync(DateTime at) => api.OnDatabaseAsync(db =>
            new PaymentRepository(db).ClaimDueAsync(at, at.AddSeconds(15), 10, TestContext.Current.CancellationToken));
        var claim = Assert.Single(await ClaimAsync(Now));
        await ConfirmAsync(rental);
        var row = await RowOfAsync(rental);

        await RecordAsync(p => p.RecordAcceptedAsync(claim, Later, Later));
        await RecordAsync(p => p.RecordRefusedAsync(claim, "answered 422"));
        await RecordAsync(p => p.RecordFailedAsync(claim, "answered 503", Later));

        Assert.Contains("\"Paid\"", row);
        Assert.Equal(row, await RowOfAsync(rental));
        Assert.Empty(await ClaimAsync(Now.AddDays(1)));
    }

    [Fact]
    public async Task The_confirmation_is_one_trip_to_the_database()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(Now));
        var trips = new DatabaseTrips();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(api.ConnectionString).AddInterceptors(trips.Interceptors).Options);
        var payments = new PaymentRepository(db);

        await payments.ConfirmAsync(rental, Due, "evt_a", Now);
        Assert.Equal(["UPDATE Payments"], trips.Take());

        // Only one that changed nothing asks why
        await payments.ConfirmAsync(rental, Due, "evt_a", Now);
        Assert.Equal(["UPDATE Payments", "SELECT Payments"], trips.Take());
    }
}
