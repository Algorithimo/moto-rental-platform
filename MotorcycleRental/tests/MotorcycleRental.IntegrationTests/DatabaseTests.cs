using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Api.LiveUpdates;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

[Collection(ApiCollection.Name)]
public class DatabaseTests(ApiFixture api)
{
    [Fact]
    public async Task The_database_is_created_by_the_migrations_and_none_is_pending()
    {
        var applied = await api.OnDatabaseAsync(async db => (await db.Database.GetAppliedMigrationsAsync()).ToList());
        var known = await api.OnDatabaseAsync(db => Task.FromResult(db.Database.GetMigrations().ToList()));
        var pending = await api.OnDatabaseAsync(async db => (await db.Database.GetPendingMigrationsAsync()).ToList());

        Assert.NotEmpty(known);
        Assert.Equal(known, applied);
        Assert.Empty(pending);
    }

    [Fact]
    public async Task The_model_has_no_change_waiting_for_a_migration()
    {
        Assert.False(await api.OnDatabaseAsync(db => Task.FromResult(db.Database.HasPendingModelChanges())));
    }

    [Fact]
    public void The_suite_runs_without_a_broker()
    {
        // what works in the background reads the changes for the open screens, and no broker
        Assert.Equal([typeof(LiveUpdatesService)], api.HostedServices().Where(type => type.Namespace!.StartsWith("MotorcycleRental", StringComparison.Ordinal)));
    }
}
