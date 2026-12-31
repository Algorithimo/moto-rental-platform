using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What the migration of #68 does to the payments stored before it, in a database of its own.</summary>
[Collection(ApiCollection.Name)]
public class PaymentConfirmationMigrationTests(ApiFixture api)
{
    private const string Waiting = "00000000-0000-0000-0000-000000000001", Refused = "00000000-0000-0000-0000-000000000002";

    private const string Rows = """
        SELECT (to_jsonb(p) - 'EventId' - 'ConfirmedAt')::text AS "Value" FROM "Payments" p ORDER BY "RentalId"
        """;

    [Fact]
    public async Task Payments_stored_before_it_are_read_as_before_and_can_be_paid()
    {
        var connection = new NpgsqlConnectionStringBuilder(api.ConnectionString) { Database = "payments_" + Guid.NewGuid().ToString("N") }.ConnectionString;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261230221149_AddPayments", TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlRawAsync($"""
                INSERT INTO "Drivers" ("Id", "Subject", "Identifier", "Name", "CNPJ", "BirthDate", "CNHNumber", "CNHType", "CreatedAt", "UpdatedAt")
                VALUES ('{Waiting}', 'one', 'DRV-1', 'Driver One', '12345678000195', '1990-05-15', '12345678901', 'A', now(), now());
                INSERT INTO "Motorcycles" ("Id", "Identifier", "Year", "Model", "Plate", "CreatedAt", "UpdatedAt")
                VALUES ('{Waiting}', 'MOTO-1', 2030, 'Model A', 'ABC1D23', now(), now());
                INSERT INTO "Rentals" ("Id", "MotorcycleId", "DriverId", "Plan", "StartDate", "ExpectedEndDate", "EndDate", "DailyRate", "TotalAmount", "Status", "FinalAmount", "CreatedAt", "UpdatedAt")
                SELECT id::uuid, '{Waiting}', '{Waiting}', 'Days7', '2030-06-11', '2030-06-18', '2030-06-18', 30, 210, 'Completed', 210, now(), now() FROM unnest(ARRAY['{Waiting}', '{Refused}']) id;
                INSERT INTO "Payments" ("Id", "RentalId", "AmountInCents", "Status", "Attempts", "LastError", "NextAttemptAt", "AcceptedAt", "CreatedAt", "UpdatedAt") VALUES
                (gen_random_uuid(), '{Waiting}', 21000, 'Waiting', 0, NULL, now(), now(), now(), now()),
                (gen_random_uuid(), '{Refused}', 21000, 'Refused', 1, 'answered 422', now(), NULL, now(), now())
                """, TestContext.Current.CancellationToken);
            var before = await db.Database.SqlQueryRaw<string>(Rows).ToListAsync(TestContext.Current.CancellationToken);

            await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(before, await db.Database.SqlQueryRaw<string>(Rows).ToListAsync(TestContext.Current.CancellationToken));
            var read = await db.Payments.AsNoTracking().OrderBy(p => p.RentalId).ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal([PaymentStatus.Waiting, PaymentStatus.Refused], read.Select(p => p.Status));
            Assert.All(read, p => Assert.Equal((null, null), (p.EventId, p.ConfirmedAt)));

            var payments = new PaymentRepository(db);
            foreach (var payment in read)
            {
                Assert.Equal(ConfirmationOutcome.PaidNow, (await payments.ConfirmAsync(payment.RentalId, 21000, "evt_a", DateTime.UtcNow)).Outcome);
            }
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
