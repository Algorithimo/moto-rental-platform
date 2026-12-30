using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Api.Idempotency;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>
/// What the middleware does when the store or the endpoint fails, and what it takes for the same address. The
/// scenarios of a client are integration tests, against the real database.
/// </summary>
public class IdempotencyMiddlewareTests
{
    private static readonly FixedClock Clock = FixedClock.On(2030, 6, 10);
    private static readonly IdempotencySettings Settings = new(TimeSpan.FromHours(24), TimeSpan.FromSeconds(60), TimeSpan.FromHours(24));

    private sealed class Store : IIdempotencyStore
    {
        public List<IdempotencyClaim> Claims { get; } = [];
        public List<(StoredAnswer Answer, DateTime ExpiresAt)> Kept { get; } = [];
        public int Released { get; private set; }
        public bool Fails { get; init; }

        public Task<int> RemoveExpiredAsync(DateTime expiredUntil, int max, CancellationToken cancellationToken) => Task.FromResult(0);

        public Task<KeyHolder?> ClaimAsync(IdempotencyClaim claim)
        {
            Claims.Add(claim);
            return Task.FromResult<KeyHolder?>(null);
        }

        public Task<bool> CompleteAsync(Guid claimId, StoredAnswer answer, DateTime expiresAt)
        {
            if (Fails) throw new IOException("the store");
            Kept.Add((answer, expiresAt));
            return Task.FromResult(true);
        }

        public Task ReleaseAsync(Guid claimId)
        {
            if (Fails) throw new IOException("the store");
            Released++;
            return Task.CompletedTask;
        }
    }

    private static async Task<(int Status, string Body)> SendAsync(Store store, RequestDelegate endpoint, string path = "/api/rentals", string method = "POST", string subject = "ana")
    {
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", subject)], "test")) };
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new IdempotentAttribute()), "marked"));
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.Headers["Idempotency-Key"] = "key";
        var sent = new MemoryStream();
        context.Response.Body = sent;

        await new IdempotencyMiddleware(endpoint, Settings, Clock, NullLogger<IdempotencyMiddleware>.Instance).InvokeAsync(context, store);

        return (context.Response.StatusCode, Encoding.UTF8.GetString(sent.ToArray()));
    }

    private static RequestDelegate Answering(int status) => context =>
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsync("the answer");
    };

    [Fact]
    public async Task An_answer_is_kept_until_24_hours_after_the_request_came()
    {
        var store = new Store();

        Assert.Equal((201, "the answer"), await SendAsync(store, Answering(201)));

        var claim = Assert.Single(store.Claims);
        var kept = Assert.Single(store.Kept);
        Assert.Equal(TimeSpan.FromSeconds(60), claim.ExpiresAt - claim.ClaimedAt);
        Assert.Equal(TimeSpan.FromHours(24), kept.ExpiresAt - claim.ClaimedAt);
        Assert.Equal((201, "the answer"), (kept.Answer.Status, Encoding.UTF8.GetString(kept.Answer.Body)));
    }

    [Fact]
    public async Task An_answer_that_cannot_be_stored_is_still_given()
    {
        Assert.Equal((201, "the answer"), await SendAsync(new Store { Fails = true }, Answering(201)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_error_of_the_operation_is_the_one_that_is_told(bool storeFails)
    {
        var store = new Store { Fails = storeFails };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SendAsync(store, _ => throw new InvalidOperationException("the operation")));

        Assert.Equal("the operation", error.Message);
        Assert.Equal(storeFails ? 0 : 1, store.Released);
        Assert.Empty(store.Kept);
    }

    [Theory]
    [InlineData(500, 1, 0)]
    [InlineData(503, 1, 0)]
    [InlineData(499, 0, 1)]
    public async Task An_answer_that_says_the_system_failed_gives_the_key_back(int status, int released, int kept)
    {
        var store = new Store();

        Assert.Equal((status, "the answer"), await SendAsync(store, Answering(status)));

        Assert.Equal((released, kept), (store.Released, store.Kept.Count));
    }

    [Fact]
    public async Task One_address_written_in_another_way_is_the_same_and_another_method_is_not()
    {
        var store = new Store();

        await SendAsync(store, Answering(200), "/api/rentals/abc/return");
        await SendAsync(store, Answering(200), "/API/Rentals/ABC/return/");
        await SendAsync(store, Answering(200), "/api/rentals/abd/return");
        await SendAsync(store, Answering(200), "/api/rentals/abc/return", "PUT");

        var scopes = store.Claims.Select(c => c.Scope).ToList();
        Assert.Equal(scopes[0], scopes[1]);
        Assert.Equal(3, scopes.Distinct().Count());
        Assert.All(scopes, scope => Assert.Equal(64, scope.Length));
    }

    [Fact]
    public async Task One_key_of_two_people_is_two_keys()
    {
        var store = new Store();

        await SendAsync(store, Answering(200), subject: "ana");
        await SendAsync(store, Answering(200), subject: "bruno");
        await SendAsync(store, Answering(200), subject: "ana");

        var scopes = store.Claims.Select(c => c.Scope).ToList();
        Assert.NotEqual(scopes[0], scopes[1]);
        Assert.Equal(scopes[0], scopes[2]);
    }
}
