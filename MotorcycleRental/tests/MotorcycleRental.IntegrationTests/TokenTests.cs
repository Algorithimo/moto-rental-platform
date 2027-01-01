using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using MotorcycleRental.Api.Security;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>Which token the API believes, asked on the registration of a motorcycle (#28).</summary>
[Collection(ApiCollection.Name)]
public class TokenTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly string[] AdminOnly = ["admin"];

    private readonly HttpClient _client = api.NewClient();

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_good_token_is_accepted()
    {
        var answer = await _client.SignIn(api.Issuer.Token(["admin"])).RegisterMotorcycleAsync();

        answer.AssertCreated();
    }

    [Fact]
    public async Task With_no_token_the_answer_is_401() => await AssertRefusedAsync(token: null, HttpStatusCode.Unauthorized, SignInFirst);

    [Fact]
    public async Task With_another_role_the_answer_is_403() =>
        await AssertRefusedAsync(api.Issuer.Token(["driver"]), HttpStatusCode.Forbidden, NotAllowed);

    [Fact]
    public async Task With_no_role_the_answer_is_403() =>
        await AssertRefusedAsync(api.Issuer.Token(roles: null), HttpStatusCode.Forbidden, NotAllowed);

    /// <summary>The claim where Keycloak puts the roles by default; the realm of the project writes them in "roles".</summary>
    [Fact]
    public async Task A_role_in_another_claim_is_not_a_role() => await AssertRefusedAsync(
        api.Issuer.Token(roles: null, t => t.Claims["realm_access"] = new Dictionary<string, object> { ["roles"] = AdminOnly }),
        HttpStatusCode.Forbidden, NotAllowed);

    [Fact]
    public async Task A_role_taken_away_is_worth_until_the_next_token()
    {
        var before = api.Issuer.Token(["admin"]);
        (await _client.SignIn(before).RegisterMotorcycleAsync()).AssertCreated();
        (await _client.SignIn(before).RegisterMotorcycleAsync(plate: "XYZ9K87")).AssertCreated();

        var refused = await _client.SignIn(api.Issuer.Token(["driver"])).RegisterMotorcycleAsync(plate: "QWE1R23");

        refused.AssertProblem(HttpStatusCode.Forbidden, NotAllowed);
        Assert.Equal(2, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
    }

    /// <summary>The client of the suite is this person.</summary>
    [Fact]
    public async Task A_person_with_both_roles_does_what_each_role_may()
    {
        _client.SignIn(api.Issuer.Token(["admin", "driver"]));
        var motorcycle = await _client.RegisterMotorcycleAsync();
        var driver = await _client.SignUpWithPhotoAsync();

        (await _client.RentAsync(motorcycle.Id)).AssertCreated();
    }

    private const string NotAllowed = "Your account is not allowed to do this. Use an account with the right role.";

    private static readonly Dictionary<string, Action<SecurityTokenDescriptor>> Defects = new()
    {
        ["signed by another key"] = t => t.SigningCredentials = new(TestIssuer.NewKey(), SecurityAlgorithms.RsaSha256),
        ["signed by another key with the name of the good one"] = t => t.SigningCredentials = new(
            new RsaSecurityKey(TestIssuer.NewKey().Rsa) { KeyId = t.SigningCredentials.Key.KeyId }, SecurityAlgorithms.RsaSha256),
        ["not signed"] = t => t.SigningCredentials = null,
        ["of another issuer"] = t => t.Issuer = "https://issuer.test/realms/another",
        ["for another audience, as an identity token of the front end"] = t => t.Audience = "moto-rental-web",
        ["with no expiry"] = t => t.Expires = null,
        ["that expired 31 seconds ago"] = t => t.Expires = DateTime.UtcNow.AddSeconds(-31),
    };

    public static TheoryData<string> EachDefect => [.. Defects.Keys];

    [Theory]
    [MemberData(nameof(EachDefect))]
    public async Task A_token_that_is_not_good_is_refused(string defect) =>
        await AssertRefusedAsync(api.Issuer.Token(["admin"], Defects[defect]), HttpStatusCode.Unauthorized, SignInFirst);

    /// <summary>
    /// A search by nobody would find the driver stored before there was a sign-in, who has no person, and rent in their name.
    /// The other addresses are refused too, also the ones that ask for no driver.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("256 characters")]
    public async Task A_token_that_does_not_say_who_is_refused(string? subject)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        (await api.Client.SignUpDriverAsync()).AssertCreated();
        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlAsync($"""UPDATE "Drivers" SET "Subject" = NULL"""));
        _client.SignIn(api.Issuer.Token(["driver"], t =>
        {
            if (subject is null) t.Claims.Remove("sub");
            else t.Claims["sub"] = subject == "256 characters" ? new string('s', 256) : subject;
        }));

        (await _client.RentAsync(motorcycle.Id)).AssertProblem(HttpStatusCode.Unauthorized, SignInFirst);
        (await _client.ReadAsync("/api/drivers/me")).AssertProblem(HttpStatusCode.Unauthorized, SignInFirst);
        (await _client.ReadAsync("/api/motorcycles/available")).AssertProblem(HttpStatusCode.Unauthorized, SignInFirst);

        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
    }

    [Fact]
    public async Task A_person_with_the_longest_id_a_provider_may_give_signs_up()
    {
        _client.SignIn(api.Issuer.Token(["driver"], subject: new string('s', 255)));

        (await _client.SignUpDriverAsync()).AssertCreated();
    }

    [Fact]
    public async Task A_text_that_is_not_a_token_is_refused() =>
        await AssertRefusedAsync("not-a-token", HttpStatusCode.Unauthorized, SignInFirst);

    /// <summary>Written line by line to the real web server, because an HTTP client may join the two in one.</summary>
    [Fact]
    public async Task Two_Authorization_values_are_refused()
    {
        await using var host = api.NewHost(_ => { }).OnTheWebServer();
        using var client = host.CreateClient();
        var token = api.Issuer.Token(["admin"]);

        Assert.StartsWith("HTTP/1.1 200", await StatusLineAsync(client, token));
        Assert.StartsWith("HTTP/1.1 401", await StatusLineAsync(client, token, token));
    }

    private static async Task<string?> StatusLineAsync(HttpClient client, params string[] tokens)
    {
        using var socket = new TcpClient();
        await socket.ConnectAsync("127.0.0.1", client.BaseAddress!.Port, TestContext.Current.CancellationToken);
        var headers = string.Concat(tokens.Select(token => $"Authorization: Bearer {token}\r\n"));
        await socket.GetStream().WriteAsync(
            Encoding.ASCII.GetBytes($"GET /api/motorcycles/available HTTP/1.1\r\nHost: localhost\r\n{headers}\r\n"), TestContext.Current.CancellationToken);
        return await new StreamReader(socket.GetStream()).ReadLineAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The clocks of the API and of the provider may differ a little.</summary>
    [Fact]
    public async Task A_token_that_expired_20_seconds_ago_is_accepted()
    {
        var token = api.Issuer.Token(["admin"], t => t.Expires = DateTime.UtcNow.AddSeconds(-20));

        (await _client.SignIn(token).RegisterMotorcycleAsync()).AssertCreated();
    }

    /// <summary>The suite runs in 2030, by the clock of the business, and a token of now ended years before that.</summary>
    [Fact]
    public async Task The_day_of_the_business_does_not_decide_the_life_of_a_token()
    {
        await using var host = api.HostAt("2040-01-01T12:00:00Z");
        using var client = host.CreateClient();

        (await client.SignIn(api.Issuer.Token(["admin"])).RegisterMotorcycleAsync()).AssertCreated();
    }

    /// <summary>A rental waits in the database behind another one, which is given up only after the token ended.</summary>
    [Fact]
    public async Task The_token_ends_while_the_request_runs()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpWithPhotoAsync();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services => services.AddSingleton(provider =>
            AuthenticationSettings.Read(provider.GetRequiredService<IConfiguration>()) with { ClockTolerance = TimeSpan.Zero })));
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.ReadAsync("/api/motorcycles/available")).Status); // the keys are in memory

        Task<Answer> renting;
        await using (await HeldTransaction.OfARentalAsync(api, driver.Id, motorcycle.Id))
        {
            // shorter than the three seconds a request waits for a lock
            var ends = DateTime.UtcNow.AddSeconds(2);
            client.SignIn(api.Issuer.Token(["driver"], t => t.Expires = ends));
            renting = client.RentAsync(motorcycle.Id);
            await api.UntilWaitingForALockAsync();
            await Eventually.TrueAsync(() => Task.FromResult(DateTime.UtcNow > ends), "the token ends");
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.ReadAsync("/api/motorcycles/available")).Status);
        }

        (await renting).AssertCreated();
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
    }

    /// <summary>The address of the document may point to another realm by mistake: the people of that realm are not believed.</summary>
    [Fact]
    public async Task The_issuer_of_the_setting_decides_and_not_the_one_of_the_document()
    {
        const string ofTheSetting = "https://issuer.test/realms/the-right-one";
        await using var host = api.NewHost(b => b
            .UseSetting("Authentication:Issuer", ofTheSetting)
            .UseSetting("Authentication:MetadataAddress", $"{TestIssuer.Issuer}/.well-known/openid-configuration"));
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SignIn(api.Issuer.Token(["admin"])).RegisterMotorcycleAsync(year: 2024)).Status);
        (await client.SignIn(api.Issuer.Token(["admin"], t => t.Issuer = ofTheSetting)).RegisterMotorcycleAsync(year: 2024)).AssertCreated();
    }

    private const string SignInFirst = "Sign in to do this. If you had signed in, sign in again: your session may have ended.";

    /// <summary>The refusal says what to do, neither it nor its headers say what was wrong with the token, and nothing is stored.</summary>
    private async Task AssertRefusedAsync(string? token, HttpStatusCode status, string sentence)
    {
        using var response = await _client.SignIn(token).PostAsJsonAsync("/api/admin/motorcycles",
            new { identifier = "MOTO-001", year = 2024, model = "Model A", plate = "ABC1D23" }, TestContext.Current.CancellationToken);

        (await Answer.FromAsync(response)).AssertProblem(status, sentence);
        if (status == HttpStatusCode.Unauthorized) Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).ToString());
        Assert.Equal((0, 0), await api.OnDatabaseAsync(async db => (await db.Motorcycles.CountAsync(), await db.OutboxMessages.CountAsync())));
    }
}
