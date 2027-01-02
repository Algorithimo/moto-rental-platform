using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>Which facts leave a row in the table of changes, and with what (#69, D304). The triggers of the database write it.</summary>
[Collection(ApiCollection.Name)]
public class LiveChangeRowTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private sealed record Row(LiveChangeKind Kind, Guid Record, PaymentStatus? Payment = null, bool? Available = null, string? Person = null);

    private Task<List<Row>> RowsAsync() => api.OnDatabaseAsync(db => db.LiveChanges.OrderBy(c => c.CreatedAt)
        .Select(c => new Row(c.Kind, c.RecordId, c.PaymentStatus, c.Available, c.Subject)).ToListAsync(TestContext.Current.CancellationToken));

    private Task<int> EmptyAsync() => api.OnDatabaseAsync(db => db.LiveChanges.ExecuteDeleteAsync(TestContext.Current.CancellationToken));

    [Fact]
    public async Task A_rental_says_that_the_motorcycle_is_taken_and_its_return_that_it_is_free()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        await api.Client.SignUpWithPhotoAsync();
        Assert.Empty(await RowsAsync());

        var rental = await api.Client.RentAsync(motorcycle.Id);
        rental.AssertCreated();
        Assert.Equal([new Row(LiveChangeKind.Availability, motorcycle.Id, Available: false)], await RowsAsync());

        var returned = await api.Client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" });
        Assert.Equal(HttpStatusCode.OK, returned.Status);
        Assert.Equal(
            [new Row(LiveChangeKind.Availability, motorcycle.Id, Available: false), new Row(LiveChangeKind.Availability, motorcycle.Id, Available: true)],
            await RowsAsync());
    }

    /// <summary>The time is the one of the statement and not of the start of the transaction, or a long one would hide its rows (F29).</summary>
    [Fact]
    public async Task The_time_of_a_row_is_of_the_moment_it_was_written_by_the_clock_of_the_database()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpWithPhotoAsync();

        await using var held = await HeldTransaction.StartAsync(api, async db =>
        {
            await db.Database.ExecuteSqlRawAsync("SELECT pg_sleep(0.3)", TestContext.Current.CancellationToken);
            await InsertRentalAsync(db, driver.Id, motorcycle.Id);
            Assert.True(await db.Database.SqlQueryRaw<bool>("""SELECT "CreatedAt" > now() + interval '0.25 s' AS "Value" FROM "LiveChanges" """)
                .SingleAsync(TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task A_payment_that_is_paid_says_it_once_to_the_person_of_the_rental()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));
        await EmptyAsync();

        foreach (var (body, id) in new[]
        {
            (SignedEvents.Paid(rental, amountInCents: 1), "evt_another_amount"), (SignedEvents.Paid(rental), "evt_a"),
            (SignedEvents.Paid(rental), "evt_a"), (SignedEvents.Paid(rental), "evt_b"), (SignedEvents.Paid(rental, amountInCents: 1), "evt_c")
        })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await api.SendEventAsync(body, id)).Status);
        }

        Assert.Equal([new Row(LiveChangeKind.Payment, rental, PaymentStatus.Paid, Person: TestIssuer.Subject)], await RowsAsync());
    }

    [Fact]
    public async Task A_charge_refused_for_good_says_it_and_one_that_was_accepted_or_failed_says_nothing()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));
        await EmptyAsync();

        await api.OnDatabaseAsync(async db =>
        {
            var payments = new PaymentRepository(db);
            var now = DateTime.UtcNow;
            var claim = Assert.Single(await payments.ClaimDueAsync(now.AddMinutes(1), now.AddMinutes(2), 10, TestContext.Current.CancellationToken));
            await payments.RecordFailedAsync(claim, "no answer", now);
            await payments.RecordAcceptedAsync(claim, now, now);
            Assert.Empty(await RowsAsync());
            await payments.RecordRefusedAsync(claim, "answered 422");
        });

        Assert.Equal([new Row(LiveChangeKind.Payment, rental, PaymentStatus.Refused, Person: TestIssuer.Subject)], await RowsAsync());
    }

    /// <summary>A driver stored before #29 has no person, so nobody can sign in as them.</summary>
    [Fact]
    public async Task The_payment_of_a_driver_with_no_person_says_nothing_and_is_paid()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));
        await EmptyAsync();
        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlAsync($"""UPDATE "Drivers" SET "Subject" = NULL""", TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendEventAsync(SignedEvents.Paid(rental))).Status);

        Assert.Equal(PaymentStatus.Paid, (await api.PaymentOfAsync(rental)).Status);
        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task A_notification_says_its_id()
    {
        await api.OnDatabaseAsync(async db =>
        {
            using var unitOfWork = new UnitOfWork(db);
            var handler = new MotorcycleCreatedHandler(unitOfWork, new MotorcycleNotificationSettings(2024));
            var registered = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-001", 2024, "Model A", "ABC1D23");
            Assert.Equal(NotificationOutcome.Stored, await handler.HandleAsync(registered));
            Assert.Equal(NotificationOutcome.AlreadyHandled, await handler.HandleAsync(registered));
        });

        var notification = Assert.Single((await api.Client.ReadAsync("/api/admin/notifications")).Data.GetProperty("items").EnumerateArray());
        Assert.Equal([new Row(LiveChangeKind.Notification, notification.GetProperty("id").GetGuid())], await RowsAsync());
    }

    /// <summary>The index that keeps one active rental for each motorcycle refuses the second, and the row goes with it (F26).</summary>
    [Fact]
    public async Task A_rental_that_the_database_refuses_says_nothing()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpWithPhotoAsync();
        (await api.Client.RentAsync(motorcycle.Id)).AssertCreated();
        await EmptyAsync();

        var refusal = await Assert.ThrowsAsync<PostgresException>(() => api.OnDatabaseAsync(db => InsertRentalAsync(db, driver.Id, motorcycle.Id)));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, refusal.SqlState);
        Assert.Empty(await RowsAsync());
    }

    private static Task<int> InsertRentalAsync(AppDbContext db, Guid driver, Guid motorcycle) => db.Database.ExecuteSqlAsync($"""
        INSERT INTO "Rentals" ("Id", "MotorcycleId", "DriverId", "Plan", "StartDate", "ExpectedEndDate", "EndDate", "DailyRate", "TotalAmount", "Status", "CreatedAt", "UpdatedAt")
        VALUES (gen_random_uuid(), {motorcycle}, {driver}, 'Days7', '2030-06-11', '2030-06-18', '2030-06-18', 30, 210, 'Active', now(), now())
        """, TestContext.Current.CancellationToken);

    [Fact]
    public async Task The_migration_goes_down_with_its_triggers_and_functions_and_up_again()
    {
        var connection = new NpgsqlConnectionStringBuilder(api.ConnectionString) { Database = "live_" + Guid.NewGuid().ToString("N") }.ConnectionString;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        Task<int> OfOursAsync() => db.Database.SqlQueryRaw<int>("""
            SELECT ((SELECT count(*) FROM pg_trigger WHERE NOT tgisinternal)
                  + (SELECT count(*) FROM pg_proc WHERE pronamespace = 'public'::regnamespace))::int AS "Value"
            """).SingleAsync(TestContext.Current.CancellationToken);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);
            // four triggers and three functions: a rental has one for what begins it and one for what ends it
            Assert.Equal(7, await OfOursAsync());

            await migrator.MigrateAsync("20270101164000_OutboxTraceParent", TestContext.Current.CancellationToken);
            Assert.Equal(0, await OfOursAsync());

            await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(7, await OfOursAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
