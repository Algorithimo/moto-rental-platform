using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Application.ExternalServices;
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
}
