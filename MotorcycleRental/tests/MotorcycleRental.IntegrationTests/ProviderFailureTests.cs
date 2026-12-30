using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// What a client receives while the identity provider fails (#28). Each test has a provider and a host of its own, which
/// has just started and has no key in memory.
/// </summary>
[Collection(ApiCollection.Name)]
public class ProviderFailureTests : IAsyncLifetime
{
    private readonly ApiFixture _api;
    private readonly TestIssuer _issuer = new();
    private readonly WebApplicationFactory<Program> _host;

    public ProviderFailureTests(ApiFixture api)
    {
        _api = api;
        _host = api.NewHost(_issuer.Serve);
    }

    public async ValueTask InitializeAsync() => await _api.ResetAsync();

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    /// <summary>The registration of a motorcycle by the administrator, with a token of the key of the moment.</summary>
    private async Task<Answer> RegisterAsync(string plate = "ABC1D23")
    {
        using var client = _host.CreateClient().SignIn(_issuer.Token(["admin"]));
        return await client.RegisterMotorcycleAsync(plate, year: 2024);
    }

    private static void AssertFailed(Answer answer) =>
        answer.AssertProblem(HttpStatusCode.InternalServerError, "An error occurred while processing your request");

    private async Task AssertStoredAsync(int motorcycles) =>
        Assert.Equal(motorcycles, await _api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));

    [Fact]
    public async Task With_the_keys_in_memory_the_API_serves_while_the_provider_is_down()
    {
        (await RegisterAsync()).AssertCreated();

        _issuer.Before = TestIssuer.IsDown;

        (await RegisterAsync("XYZ9K87")).AssertCreated();
    }

    [Fact]
    public async Task With_no_key_the_answer_is_500_until_the_provider_is_back_with_no_restart()
    {
        _issuer.Before = TestIssuer.IsDown;
        using var nobody = _host.CreateClient().SignIn(null);

        AssertFailed(await RegisterAsync());
        var calls = _issuer.Calls.Count;
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.RegisterMotorcycleAsync(year: 2024)).Status);
        Assert.Equal(HttpStatusCode.OK, (await nobody.ReadAsync("/api/rentals/plans")).Status);
        Assert.Equal(calls, _issuer.Calls.Count);
        await AssertStoredAsync(0);

        _issuer.Before = TestIssuer.Works;
        (await RegisterAsync()).AssertCreated();
    }

    [Fact]
    public async Task A_provider_that_fails_half_way_leaves_no_half_configuration()
    {
        _issuer.Before = (address, stop) => address.EndsWith("/keys", StringComparison.Ordinal) ? TestIssuer.IsDown(address, stop) : Task.CompletedTask;

        AssertFailed(await RegisterAsync());
        await AssertStoredAsync(0);

        _issuer.Before = TestIssuer.Works;
        (await RegisterAsync()).AssertCreated();
    }

    [Fact]
    public async Task A_slow_provider_makes_only_the_first_request_wait()
    {
        _issuer.Before = (_, stop) => Task.Delay(300, stop);
        (await RegisterAsync()).AssertCreated();
        var calls = _issuer.Calls.Count;

        (await RegisterAsync("XYZ9K87")).AssertCreated();

        Assert.Equal((2, 2), (calls, _issuer.Calls.Count));
    }
}
