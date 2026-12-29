using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Infrastructure.Idempotency;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Infrastructure.Idempotency;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>Who has a key, decided by the database (#73, ADR 0009). Each call has a connection of its own, as another process would.</summary>
[Collection(ApiCollection.Name)]
public class IdempotencyStoreTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly DateTime Now = new(2030, 6, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly StoredAnswer Created = new(201, "application/json; charset=utf-8", "/api/rentals/1", [1, 2, 3]);

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static IdempotencyClaim Claim(string key = "key", string scope = "scope", string hash = "hash", DateTime? at = null) =>
        new(Guid.NewGuid(), scope, key, hash, at ?? Now, (at ?? Now).AddSeconds(60));

    private async Task<T> OnStoreAsync<T>(Func<IIdempotencyStore, Task<T>> work)
    {
        await using var scope = api.OnHost(services => services.CreateAsyncScope());
        return await work(scope.ServiceProvider.GetRequiredService<IIdempotencyStore>());
    }

    private Task<KeyHolder?> ClaimAsync(IdempotencyClaim claim) => OnStoreAsync(store => store.ClaimAsync(claim));

    private Task<bool> CompleteAsync(IdempotencyClaim claim, DateTime expiresAt) =>
        OnStoreAsync(store => store.CompleteAsync(claim.Id, Created, expiresAt));

    [Fact]
    public async Task A_key_is_taken_once_and_the_next_request_is_told_who_has_it()
    {
        Assert.Null(await ClaimAsync(Claim(hash: "first")));

        Assert.Equal(new KeyHolder("first", null), await ClaimAsync(Claim(hash: "second")));
        Assert.Null(await ClaimAsync(Claim(key: "KEY")));
        Assert.Null(await ClaimAsync(Claim(scope: "another scope")));
    }

    [Fact]
    public async Task The_answer_is_kept_as_it_was_sent()
    {
        var first = Claim();
        await ClaimAsync(first);

        Assert.True(await CompleteAsync(first, Now.AddHours(24)));

        var holder = await ClaimAsync(Claim(at: Now.AddHours(23)));
        Assert.Equal((Created.Status, Created.ContentType, Created.Location), (holder!.Answer!.Status, holder.Answer.ContentType, holder.Answer.Location));
        Assert.Equal(Created.Body, holder.Answer.Body);
    }

    [Fact]
    public async Task What_expired_is_taken_over_whole()
    {
        var first = Claim(hash: "first");
        await ClaimAsync(first);
        await CompleteAsync(first, Now.AddHours(24));

        Assert.Null(await ClaimAsync(Claim(hash: "second", at: Now.AddHours(24))));

        // nothing of the first request is left: the second is running
        Assert.Equal(new KeyHolder("second", null), await ClaimAsync(Claim(at: Now.AddHours(24))));
    }

    [Fact]
    public async Task A_request_whose_claim_was_taken_over_can_neither_store_nor_release()
    {
        var slow = Claim(hash: "slow");
        await ClaimAsync(slow);
        await ClaimAsync(Claim(hash: "second", at: Now.AddSeconds(60)));

        Assert.False(await CompleteAsync(slow, Now.AddHours(24)));
        await OnStoreAsync(async store => { await store.ReleaseAsync(slow.Id); return true; });

        Assert.Equal(new KeyHolder("second", null), await ClaimAsync(Claim(at: Now.AddSeconds(61))));
    }

    [Fact]
    public async Task A_released_key_is_free()
    {
        var first = Claim();
        await ClaimAsync(first);

        await OnStoreAsync(async store => { await store.ReleaseAsync(first.Id); return true; });

        Assert.Equal(0, await api.OnDatabaseAsync(db => db.IdempotencyKeys.CountAsync()));
        Assert.Null(await ClaimAsync(Claim()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Of_many_requests_at_the_same_moment_one_takes_the_key(bool overAnExpiredOne)
    {
        if (overAnExpiredOne) await ClaimAsync(Claim(at: Now.AddMinutes(-1)));

        var holders = await Together.RunAsync(Enumerable.Range(0, 12).Select(_ => (Func<Task<KeyHolder?>>)(() => ClaimAsync(Claim()))));

        Assert.Equal(1, holders.Count(holder => holder is null));
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.IdempotencyKeys.CountAsync()));
    }

    // A key may go when it expired at this instant or before
    private static readonly DateTime Until = Now.AddHours(-24);

    private Task<KeyHolder?> ExpiringAsync(string key, DateTime expiresAt) =>
        ClaimAsync(Claim(key, at: expiresAt.AddSeconds(-60)));

    private Task<int> RemoveAsync(int max = 100) =>
        OnStoreAsync(store => store.RemoveExpiredAsync(Until, max, TestContext.Current.CancellationToken));

    private Task<List<string>> KeysAsync() =>
        api.OnDatabaseAsync(db => db.IdempotencyKeys.Select(r => r.Key).Order().ToListAsync());

    [Fact]
    public async Task A_key_goes_when_the_extra_time_after_its_expiry_has_passed_and_the_others_stay()
    {
        await ExpiringAsync("past", Until.AddHours(-1));
        await ExpiringAsync("at the limit", Until);
        await ExpiringAsync("a second after", Until.AddSeconds(1));
        await ExpiringAsync("valid", Now.AddHours(1));

        Assert.Equal(2, await RemoveAsync());

        Assert.Equal(["a second after", "valid"], await KeysAsync());
    }

    [Fact]
    public async Task One_round_removes_no_more_than_its_limit_the_oldest_first_and_repeated_rounds_finish()
    {
        foreach (var age in new[] { 3, 5, 1, 4, 2 })
        {
            await ExpiringAsync($"{age}", Until.AddHours(-age));
        }

        Assert.Equal(2, await RemoveAsync(2));
        Assert.Equal(["1", "2", "3"], await KeysAsync());
        Assert.Equal(2, await RemoveAsync(2));
        Assert.Equal(1, await RemoveAsync(2));
        Assert.Equal(0, await RemoveAsync(2));
        Assert.Empty(await KeysAsync());
    }

    [Fact]
    public async Task A_key_being_taken_over_is_left_alone_and_the_removal_does_not_wait()
    {
        await ExpiringAsync("key", Until);
        var next = Claim(hash: "next");
        await using var takeOver = await HeldTransaction.StartAsync(api, db => new IdempotencyStore(db).ClaimAsync(next));

        Assert.Equal(0, await RemoveAsync().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        await takeOver.CommitAsync();

        Assert.Equal(next.Id, await api.OnDatabaseAsync(db => db.IdempotencyKeys.Select(r => r.Id).SingleAsync()));
    }

    [Fact]
    public async Task A_request_that_meets_a_removal_waits_for_it_and_takes_the_key()
    {
        await ExpiringAsync("key", Until);
        var next = Claim(hash: "next");
        await using var removal = await HeldTransaction.StartAsync(api,
            db => new IdempotencyStore(db).RemoveExpiredAsync(Until, 100, TestContext.Current.CancellationToken));

        var claim = ClaimAsync(next);
        await api.UntilWaitingForALockAsync();
        await removal.CommitAsync();

        Assert.Null(await claim);
        Assert.Equal(next.Id, await api.OnDatabaseAsync(db => db.IdempotencyKeys.Select(r => r.Id).SingleAsync()));
    }

    [Fact]
    public async Task Keys_taken_over_and_removed_at_the_same_moment_are_never_lost()
    {
        for (var time = 0; time < 10; time++)
        {
            await api.ResetAsync();
            var keys = Enumerable.Range(0, 20).Select(i => $"key {i}").ToList();
            foreach (var key in keys) await ExpiringAsync(key, Until);
            var claims = keys.Select(key => Claim(key)).ToList();

            var taken = 0;
            await Together.RunAsync(claims.SelectMany(claim => new Func<Task<bool>>[]
            {
                async () => { if (await ClaimAsync(claim) is null) Interlocked.Increment(ref taken); return true; },
                async () => { await RemoveAsync(3); return true; }
            }));

            Assert.Equal(claims.Count, taken);
            var stored = await api.OnDatabaseAsync(db => db.IdempotencyKeys.Select(r => r.Id).ToListAsync());
            Assert.Equal(claims.Select(c => c.Id).Order(), stored.Order());
        }
    }

    [Fact]
    public async Task An_answer_being_kept_during_a_removal_stays()
    {
        var slow = Claim(at: Until.AddSeconds(-60));
        await ClaimAsync(slow);
        await using var keeping = await HeldTransaction.StartAsync(api,
            db => new IdempotencyStore(db).CompleteAsync(slow.Id, Created, Now.AddHours(24)));

        Assert.Equal(0, await RemoveAsync().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        await keeping.CommitAsync();

        Assert.Equal(Created.Status, (await ClaimAsync(Claim()))!.Answer!.Status);
    }

    [Fact]
    public async Task Two_removals_at_once_take_different_rows_and_neither_waits()
    {
        for (var age = 1; age <= 5; age++) await ExpiringAsync($"{age}", Until.AddHours(-age));
        var first = 0;
        await using var held = await HeldTransaction.StartAsync(api, async db =>
            first = await new IdempotencyStore(db).RemoveExpiredAsync(Until, 2, TestContext.Current.CancellationToken));

        var second = await RemoveAsync().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await held.CommitAsync();

        Assert.Equal((2, 3), (first, second));
        Assert.Empty(await KeysAsync());
    }

    [Fact]
    public async Task An_answer_that_comes_after_its_claim_was_removed_is_not_kept_and_the_key_is_free()
    {
        var slow = Claim(at: Until.AddSeconds(-60));
        await ClaimAsync(slow);

        Assert.Equal(1, await RemoveAsync());

        Assert.False(await CompleteAsync(slow, Now.AddHours(24)));
        Assert.Empty(await KeysAsync());
        Assert.Null(await ClaimAsync(Claim()));
    }
}
