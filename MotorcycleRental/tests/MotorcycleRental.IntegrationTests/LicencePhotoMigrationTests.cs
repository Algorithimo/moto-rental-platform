using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What the migration of #24 does to the photos stored before it, in a database of its own.</summary>
[Collection(ApiCollection.Name)]
public class LicencePhotoMigrationTests(ApiFixture api)
{
    private sealed record Row(string Identifier, string? CNHImageUrl, string Others);

    private const string Rows = """
        SELECT "Identifier", "CNHImageUrl", (to_jsonb(d) - 'CNHImageUrl')::text AS "Others" FROM "Drivers" d ORDER BY "Identifier"
        """;

    [Fact]
    public async Task A_link_of_the_temporary_folder_becomes_null_and_nothing_else_changes()
    {
        var connection = new NpgsqlConnectionStringBuilder(api.ConnectionString) { Database = "photos_" + Guid.NewGuid().ToString("N") }.ConnectionString;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261230025839_DriverSubject", TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "Drivers" ("Id", "Subject", "Identifier", "Name", "CNPJ", "BirthDate", "CNHNumber", "CNHType", "CNHImageUrl", "CreatedAt", "UpdatedAt") VALUES
                (gen_random_uuid(), 'one', 'DRV-1', 'Driver One', '12345678000195', '1990-05-15', '12345678901', 'A', '/temp-storage/cnh/1/a.png', now(), now()),
                (gen_random_uuid(), 'two', 'DRV-2', 'Driver Two', '11222333000181', '1991-05-15', '10987654321', 'B', NULL, now(), now())
                """, TestContext.Current.CancellationToken);
            var before = await db.Database.SqlQueryRaw<Row>(Rows).ToListAsync(TestContext.Current.CancellationToken);

            await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

            var after = await db.Database.SqlQueryRaw<Row>(Rows).ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal("/temp-storage/cnh/1/a.png", before[0].CNHImageUrl);
            Assert.Equal(before.Select(row => row with { CNHImageUrl = null }), after);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
