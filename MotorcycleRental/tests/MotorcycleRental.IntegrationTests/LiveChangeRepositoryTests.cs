using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What the live channel asks of its table, on the real database (#69): every time is of the clock of the database.</summary>
[Collection(ApiCollection.Name)]
public class LiveChangeRepositoryTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly TimeSpan LookBack = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task<LiveChangeReading> ReadAsync(DateTime? lastReadAt = null) =>
        api.OnDatabaseAsync(db => new LiveChangeRepository(db).ReadAsync(lastReadAt, LookBack, Limit, TestContext.Current.CancellationToken));

    private Task<int> RemoveAsync(TimeSpan age, int max = 500) =>
        api.OnDatabaseAsync(db => new LiveChangeRepository(db).RemoveOlderAsync(age, max, Limit, TestContext.Current.CancellationToken));

    private async Task<Guid> StoreAsync(DateTime at)
    {
        var change = new LiveChange(LiveChangeKind.Payment, Guid.NewGuid(), PaymentStatus.Paid, subject: "a-person");
        await api.OnDatabaseAsync(async db =>
        {
            db.LiveChanges.Add(change);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            // the save writes the time of the machine, as in every entity
            await db.LiveChanges.Where(c => c.Id == change.Id).ExecuteUpdateAsync(c => c.SetProperty(x => x.CreatedAt, at), TestContext.Current.CancellationToken);
        });
        return change.Id;
    }

    [Fact]
    public async Task With_nothing_to_tell_it_says_the_time_of_the_database()
    {
        var reading = await ReadAsync();

        Assert.Empty(reading.Changes);
        var now = await api.OnDatabaseAsync(db => db.Database.SqlQuery<DateTime>($"SELECT now() AS \"Value\"").SingleAsync(TestContext.Current.CancellationToken));
        Assert.InRange(now - reading.ReadAt, TimeSpan.Zero, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task It_reads_from_a_minute_before_the_last_reading_the_oldest_first_and_whole()
    {
        var last = (await ReadAsync()).ReadAt;
        await StoreAsync(last.AddSeconds(-60).AddMicroseconds(-1));
        var second = await StoreAsync(last);
        var first = await StoreAsync(last.AddSeconds(-60));

        var reading = await ReadAsync(last);

        Assert.Equal([first, second], reading.Changes.Select(c => c.Id));
        Assert.Equal((LiveChangeKind.Payment, PaymentStatus.Paid, "a-person", last.AddSeconds(-60)),
            (reading.Changes[0].Kind, reading.Changes[0].PaymentStatus!.Value, reading.Changes[0].Subject, reading.Changes[0].CreatedAt));
    }

    [Fact]
    public async Task The_first_reading_starts_a_minute_before_now()
    {
        var now = (await ReadAsync()).ReadAt;
        await StoreAsync(now.AddSeconds(-61));
        var change = await StoreAsync(now.AddSeconds(-40));

        Assert.Equal(change, Assert.Single((await ReadAsync()).Changes).Id);
    }

    /// <summary>The row has a time before the reading that could not see it: what a pointer to the last one would lose (F29).</summary>
    [Fact]
    public async Task A_change_committed_after_a_reading_that_did_not_see_it_is_in_the_next()
    {
        var (late, writtenAt) = (Guid.Empty, default(DateTime));
        await using var held = await HeldTransaction.StartAsync(api, async db =>
        {
            db.MotorcycleEvents.Add(new MotorcycleEvent(Guid.NewGuid(), EventType.MotorcycleCreated, 2024, "{}", Guid.NewGuid()));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            (late, writtenAt) = await db.LiveChanges.Select(c => new ValueTuple<Guid, DateTime>(c.Id, c.CreatedAt)).SingleAsync(TestContext.Current.CancellationToken);
        });
        var reading = await ReadAsync();
        Assert.Empty(reading.Changes);
        Assert.True(writtenAt < reading.ReadAt);

        await held.CommitAsync();

        Assert.Equal(late, Assert.Single((await ReadAsync(reading.ReadAt)).Changes).Id);
    }

    [Fact]
    public async Task It_removes_what_is_older_than_the_age_by_parts_the_oldest_first()
    {
        var now = (await ReadAsync()).ReadAt;
        await StoreAsync(now.AddMinutes(-62));
        await StoreAsync(now.AddMinutes(-63));
        var oldest = await StoreAsync(now.AddMinutes(-64));
        var kept = await StoreAsync(now.AddMinutes(-58));

        Assert.Equal(1, await RemoveAsync(TimeSpan.FromHours(1), max: 1));
        Assert.DoesNotContain(oldest, await LeftAsync());
        Assert.Equal(2, await RemoveAsync(TimeSpan.FromHours(1)));
        Assert.Equal([kept], await LeftAsync());
    }

    [Fact]
    public async Task Two_instances_removing_together_do_not_wait_for_each_other()
    {
        var now = (await ReadAsync()).ReadAt;
        for (var i = 0; i < 3; i++) await StoreAsync(now.AddHours(-2 - i));
        await using var other = await HeldTransaction.StartAsync(api, async db =>
            Assert.Equal(1, await new LiveChangeRepository(db).RemoveOlderAsync(TimeSpan.FromHours(1), 1, Limit, TestContext.Current.CancellationToken)));

        Assert.Equal(2, await RemoveAsync(TimeSpan.FromHours(1)).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }

    private Task<List<Guid>> LeftAsync() => api.OnDatabaseAsync(db => db.LiveChanges.Select(c => c.Id).ToListAsync(TestContext.Current.CancellationToken));
}
