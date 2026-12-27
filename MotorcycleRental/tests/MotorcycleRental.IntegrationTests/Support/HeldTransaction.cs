using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The work of another request, written with a connection of its own and stopped just before its commit, so a test
/// decides the order in which two requests meet. Disposed without a commit, it leaves nothing.
/// </summary>
public sealed class HeldTransaction : IAsyncDisposable
{
    private readonly AppDbContext _db;
    private IDbContextTransaction? _transaction;

    private HeldTransaction(AppDbContext db) => _db = db;

    public static async Task<HeldTransaction> StartAsync(ApiFixture api, Func<AppDbContext, Task> work)
    {
        var held = new HeldTransaction(new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(api.ConnectionString).Options));
        held._transaction = await held._db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await work(held._db);
        return held;
    }

    /// <summary>A rental written as code that knows nothing of the lock of the application would write it.</summary>
    public static Task<HeldTransaction> OfARentalAsync(ApiFixture api, Guid driverId, Guid motorcycleId) => StartAsync(api, async db =>
    {
        var driver = await db.Drivers.Include(d => d.Rentals).SingleAsync(d => d.Id == driverId);
        var motorcycle = await db.Motorcycles.Include(m => m.Rentals).SingleAsync(m => m.Id == motorcycleId);
        db.Rentals.Add(Rental.Create(driver, motorcycle, RentalPlan.Days7, ApiFixture.Today));
        await db.SaveChangesAsync();
    });

    public Task CommitAsync() => _transaction!.CommitAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null) await _transaction.DisposeAsync();
        await _db.DisposeAsync();
    }
}

public static class LockWaits
{
    /// <summary>Returns when this many sessions of the database are stopped, waiting for a lock that another one holds.</summary>
    public static Task UntilWaitingForALockAsync(this ApiFixture api, int sessions = 1) => Eventually.TrueAsync(
        async () => await CountAsync(api, "wait_event_type = 'Lock'") >= sessions, $"{sessions} waiting for a lock");

    /// <summary>No session waits for a lock, and none was left inside a transaction.</summary>
    public static async Task AssertNothingLeftOpenAsync(this ApiFixture api) =>
        Assert.Equal(0, await CountAsync(api, "(wait_event_type = 'Lock' OR state LIKE 'idle in transaction%')"));

    private static Task<int> CountAsync(ApiFixture api, string condition) => api.OnDatabaseAsync(db => db.Database
#pragma warning disable EF1002 // the condition is one of the two above
        .SqlQueryRaw<int>($"SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND {condition}")
#pragma warning restore EF1002
        .SingleAsync(TestContext.Current.CancellationToken));
}
