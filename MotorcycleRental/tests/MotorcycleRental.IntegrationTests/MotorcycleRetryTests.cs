using System.Data.Common;
using System.Diagnostics;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// What is tried again when registering or changing a motorcycle: a refusal is answered at once, and a failure that
/// passes is tried again from a clean start.
/// </summary>
[Collection(ApiCollection.Name)]
public class MotorcycleRetryTests(ApiFixture api) : IAsyncLifetime
{
    /// <summary>Well under the one second a retry waits, and far above the few milliseconds a refusal takes.</summary>
    private static readonly TimeSpan AtOnce = TimeSpan.FromMilliseconds(800);

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_repeated_plate_is_refused_without_waiting_for_a_retry()
    {
        await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-001");

        var watch = Stopwatch.StartNew();
        var second = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-002");
        watch.Stop();

        second.AssertRefused("Plate already exists");
        Assert.True(watch.Elapsed < AtOnce, $"The refusal took {watch.ElapsedMilliseconds} ms");
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
    }

    [Fact]
    public async Task An_invalid_new_plate_is_refused_at_once_with_the_reason()
    {
        var created = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23");

        var watch = Stopwatch.StartNew();
        var response = await api.Client.PutAsJsonAsync($"/api/admin/motorcycles/{created.Id}/plate", new { plate = "NOT-A-PLATE" },
            TestContext.Current.CancellationToken);
        watch.Stop();
        var answer = await Answer.FromAsync(response);

        answer.AssertInvalid("plate", "Plate must be in format ABC1234 or ABC1D23");
        Assert.True(watch.Elapsed < AtOnce, $"The refusal took {watch.ElapsedMilliseconds} ms");
        var stored = await api.OnDatabaseAsync(db => db.Motorcycles.AsNoTracking().SingleAsync());
        Assert.Equal("ABC1D23", stored.Plate.Value);
    }

    [Fact]
    public async Task A_save_that_fails_once_for_a_passing_reason_stores_one_motorcycle_and_one_event()
    {
        var firstInsertFails = new FirstMotorcycleInsertFails();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(firstInsertFails))));
        using var client = host.CreateClient();

        var created = await client.RegisterMotorcycleAsync(plate: "ABC1D23", year: 2020);

        Assert.True(firstInsertFails.Failed, "The failure was not injected");
        created.AssertCreated();
        var stored = await api.OnDatabaseAsync(db => db.Motorcycles.AsNoTracking().ToListAsync());
        Assert.Equal(created.Id, Assert.Single(stored).Id);
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.OutboxMessages.CountAsync()));
    }

    [Fact]
    public async Task A_save_whose_answer_is_lost_stores_one_motorcycle_and_one_event()
    {
        var firstAnswerIsLost = new FirstAnswerIsLost();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(firstAnswerIsLost))));
        using var client = host.CreateClient();

        await client.RegisterMotorcycleAsync(plate: "ABC1D23", year: 2020);

        Assert.True(firstAnswerIsLost.Lost, "The failure was not injected");
        var motorcycle = await api.OnDatabaseAsync(db => db.Motorcycles.AsNoTracking().SingleAsync());
        var waiting = await api.OnDatabaseAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync());
        Assert.Contains(motorcycle.Id.ToString(), waiting.Payload);
    }

    /// <summary>Lets the first save reach the database and then fails as a connection that dropped before the answer.</summary>
    private sealed class FirstAnswerIsLost : SaveChangesInterceptor
    {
        private int _lost;

        public bool Lost => _lost == 1;

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default) =>
            Interlocked.CompareExchange(ref _lost, 1, 0) == 0
                ? throw new NpgsqlException("The connection was dropped", new TimeoutException("No answer in time"))
                : ValueTask.FromResult(result);
    }

    /// <summary>
    /// Fails the first command that inserts a motorcycle as a dropped connection does: an error of the driver that
    /// says it is transient. Every later command runs.
    /// </summary>
    private sealed class FirstMotorcycleInsertFails : DbCommandInterceptor
    {
        private int _failed;

        public bool Failed => _failed == 1;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            FailTheFirstInsert(command);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            FailTheFirstInsert(command);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        private void FailTheFirstInsert(DbCommand command)
        {
            if (command.CommandText.Contains("INSERT INTO \"Motorcycles\"", StringComparison.Ordinal)
                && Interlocked.CompareExchange(ref _failed, 1, 0) == 0)
            {
                throw new NpgsqlException("The connection was dropped", new TimeoutException("No answer in time"));
            }
        }
    }
}
