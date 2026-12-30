using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MotorcycleRental.Api.Security;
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

    [Fact]
    public void The_limits_of_production_are_5_seconds_for_a_call_and_10_for_a_request()
    {
        var settings = _host.Services.GetRequiredService<AuthenticationSettings>();
        var options = _host.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);

        Assert.Equal((TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)), (settings.ProviderCallLimit, settings.KeysWaitLimit));
        Assert.Equal(TimeSpan.FromSeconds(5), options.Backchannel.Timeout);
    }

    /// <summary>One request reads and the others wait in line: each leaves with its own limit, and nothing is left behind.</summary>
    [Fact]
    public async Task Ten_requests_and_a_silent_provider()
    {
        await using var host = HostWithLimits(call: TimeSpan.FromMilliseconds(500), wait: TimeSpan.FromSeconds(1));
        using var administrator = host.CreateClient().SignIn(_issuer.Token(["admin"]));
        using var nobody = host.CreateClient().SignIn(null);
        _issuer.Before = TestIssuer.IsSilent;

        var clock = Stopwatch.StartNew();
        var ten = Together.RunAsync(Enumerable.Repeat<Func<Task<Answer>>>(() => administrator.RegisterMotorcycleAsync(year: 2024), 10));
        await Eventually.TrueAsync(() => Task.FromResult(_issuer.Running == 1), "the first request asks the provider");
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.RegisterMotorcycleAsync(year: 2024)).Status);
        Assert.Equal(HttpStatusCode.OK, (await nobody.ReadAsync("/api/rentals/plans")).Status);
        Assert.False(ten.IsCompleted, "who does not need the keys waited for them");
        Assert.All(await ten, AssertFailed);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(3), $"the ten answers took {clock.Elapsed}");

        var calls = _issuer.Calls.Count;
        await Eventually.TrueAsync(() => Task.FromResult(_issuer.Running == 0), "the reading that was running ends by its own limit");
        // one more: were somebody still in line, more calls than its own would be made before it
        AssertFailed(await administrator.RegisterMotorcycleAsync(year: 2024));
        Assert.Equal(calls + 1, _issuer.Calls.Count);
        await AssertStoredAsync(0);
    }

    [Fact]
    public async Task A_late_answer_of_the_provider_serves_the_next_request()
    {
        await using var host = HostWithLimits(call: TimeSpan.FromSeconds(5), wait: TimeSpan.FromMilliseconds(300));
        using var client = host.CreateClient().SignIn(_issuer.Token(["admin"]));
        _issuer.Before = (_, stop) => Task.Delay(500, stop);

        AssertFailed(await client.RegisterMotorcycleAsync(year: 2024));
        await AssertStoredAsync(0);

        await Eventually.TrueAsync(() => Task.FromResult(_issuer is { Running: 0, Calls.Count: 2 }), "the reading goes on and ends");
        (await client.RegisterMotorcycleAsync(year: 2024)).AssertCreated();
        Assert.Equal(2, _issuer.Calls.Count);
    }

    /// <summary>
    /// The first token of the new key makes the API read the keys again. A second reading by force waits for the
    /// interval of the library, five minutes in production and one second here, the least it takes.
    /// </summary>
    [Fact]
    public async Task A_new_key_is_refused_once_and_then_read_and_a_second_change_waits_for_the_interval()
    {
        await using var host = HostThatReadsAgainAfterASecond();
        using var client = host.CreateClient();
        Task<Answer> RegisterAsync(string plate) => client.SignIn(_issuer.Token(["admin"])).RegisterMotorcycleAsync(plate, year: 2024);
        (await RegisterAsync("ABC1D21")).AssertCreated();

        _issuer.ChangeKey();
        Assert.Equal(HttpStatusCode.Unauthorized, (await RegisterAsync("ABC1D22")).Status);
        await AssertStoredAsync(1);
        await Eventually.TrueAsync(() => Task.FromResult(_issuer is { Running: 0, Calls.Count: 4 }), "the keys are read again");
        await Eventually.TrueAsync(async () => (await RegisterAsync("ABC1D22")).IsCreated(), "the new key is believed");

        _issuer.ChangeKey();
        Assert.Equal(HttpStatusCode.Unauthorized, (await RegisterAsync("ABC1D23")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RegisterAsync("ABC1D23")).Status);
        Assert.Equal(4, _issuer.Calls.Count);
        await AssertStoredAsync(2);
        await Eventually.TrueAsync(async () => (await RegisterAsync("ABC1D23")).IsCreated(), "after the interval the keys are read again");
    }

    [Fact]
    public async Task When_the_new_key_cannot_be_read_the_known_one_goes_on_working()
    {
        await using var host = HostThatReadsAgainAfterASecond();
        using var client = host.CreateClient();
        var ofTheKnownKey = _issuer.Token(["admin"]);
        (await client.SignIn(ofTheKnownKey).RegisterMotorcycleAsync("ABC1D21", year: 2024)).AssertCreated();

        _issuer.ChangeKey();
        _issuer.Before = TestIssuer.IsDown;
        var ofTheNewKey = _issuer.Token(["admin"]);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SignIn(ofTheNewKey).RegisterMotorcycleAsync("ABC1D22", year: 2024)).Status);
        await Eventually.TrueAsync(() => Task.FromResult(_issuer is { Running: 0, Calls.Count: 3 }), "the reading is tried again");
        (await client.SignIn(ofTheKnownKey).RegisterMotorcycleAsync("ABC1D23", year: 2024)).AssertCreated();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SignIn(ofTheNewKey).RegisterMotorcycleAsync("ABC1D22", year: 2024)).Status);
        await AssertStoredAsync(2);

        _issuer.Before = TestIssuer.Works;
        await Eventually.TrueAsync(async () => (await client.SignIn(ofTheNewKey).RegisterMotorcycleAsync("ABC1D22", year: 2024)).IsCreated(), "after the interval the new key is read");
    }

    /// <summary>One client was reading the keys and the other was in line behind it.</summary>
    [Fact]
    public async Task Clients_that_leave_while_they_wait_change_nothing_and_the_reading_serves_the_next()
    {
        var log = new RecordedLog();
        var answers = new TaskCompletionSource();
        _issuer.Before = (_, stop) => answers.Task.WaitAsync(stop);
        await using var host = _api.NewHost(b =>
        {
            _issuer.Serve(b);
            b.ConfigureTestServices(services => services.AddSingleton<ILoggerFactory>(log));
        }).OnTheWebServer();
        using var client = host.CreateClient().SignIn(_issuer.Token(["admin"]));
        int Ended() => log.Entries.Count(e => e.Text.StartsWith("Request completed: POST", StringComparison.Ordinal));
        async Task LeaveAsync(string plate, Func<Task> when)
        {
            using var leaves = new CancellationTokenSource();
            var request = client.PostAsJsonAsync("/api/admin/motorcycles", new { identifier = "MOTO-001", year = 2024, model = "Model A", plate }, leaves.Token);
            await when();
            await leaves.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        }

        await LeaveAsync("ABC1D21", () => Eventually.TrueAsync(() => Task.FromResult(_issuer.Running == 1), "the keys are asked for"));
        await Eventually.TrueAsync(() => Task.FromResult(Ended() == 1), "the server ends the request of who was reading");
        await Eventually.TrueAsync(async () =>
        {
            // one that left before the server had it is not written, and is sent again
            await LeaveAsync("ABC1D22", () => Task.Delay(200, TestContext.Current.CancellationToken));
            return Ended() > 1;
        }, "the server ends the request of who was in line");
        Assert.Equal((1, 1), (_issuer.Running, _issuer.Calls.Count));

        answers.SetResult();
        (await client.RegisterMotorcycleAsync("ABC1D23", year: 2024)).AssertCreated();
        Assert.Equal(2, _issuer.Calls.Count);
        await AssertStoredAsync(1);
    }

    private WebApplicationFactory<Program> HostThatReadsAgainAfterASecond() => _api.NewHost(b =>
    {
        _issuer.Serve(b);
        b.ConfigureTestServices(services => services.Configure<JwtBearerOptions>(
            JwtBearerDefaults.AuthenticationScheme, options => options.RefreshInterval = TimeSpan.FromSeconds(1)));
    });

    private WebApplicationFactory<Program> HostWithLimits(TimeSpan call, TimeSpan wait) => _api.NewHost(b =>
    {
        _issuer.Serve(b);
        b.ConfigureTestServices(services => services.AddSingleton(provider =>
            AuthenticationSettings.Read(provider.GetRequiredService<IConfiguration>()) with { ProviderCallLimit = call, KeysWaitLimit = wait }));
    });
}
