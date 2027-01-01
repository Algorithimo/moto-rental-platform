using Microsoft.EntityFrameworkCore;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// While this lasts, a rental that the API inserts stops in the database, with its foreign keys already checked and
/// before its commit: a trigger waits for a lock that this holds. Triggers of one event run in the order of their names,
/// and the ones of the foreign keys start with "RI_".
/// </summary>
public sealed class StoppedRentals : IAsyncDisposable
{
    private readonly ApiFixture _api;
    private readonly HeldTransaction _held;

    private StoppedRentals(ApiFixture api, HeldTransaction held) => (_api, _held) = (api, held);

    public static async Task<StoppedRentals> StartAsync(ApiFixture api)
    {
        await RunAsync(api, """
            CREATE FUNCTION wait_for_the_test() RETURNS trigger LANGUAGE plpgsql AS
            $$ BEGIN PERFORM pg_advisory_xact_lock(192); RETURN NULL; END $$;
            CREATE TRIGGER zz_wait_for_the_test AFTER INSERT ON "Rentals" FOR EACH ROW EXECUTE FUNCTION wait_for_the_test();
            """);
        return new StoppedRentals(api, await HeldTransaction.StartAsync(api, db =>
            db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(192)", TestContext.Current.CancellationToken)));
    }

    public Task LetThemCommitAsync() => _held.CommitAsync();

    public async ValueTask DisposeAsync()
    {
        await _held.DisposeAsync();
        await RunAsync(_api, "DROP FUNCTION wait_for_the_test() CASCADE");
    }

    private static Task<int> RunAsync(ApiFixture api, string sql) =>
        api.OnDatabaseAsync(db => db.Database.ExecuteSqlRawAsync(sql, CancellationToken.None));
}
