using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>Who may open the live channel (#69): the role of the address, the origin of the page and the life of the token.</summary>
[Collection(ApiCollection.Name)]
public class LiveAccessTests(ApiFixture api) : IAsyncLifetime
{
    private readonly WebApplicationFactory<Program> _host = api.NewHost(_ => { }).OnTheWebServer();

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    /// <summary>It also proves that what measures the body of a request does not wait for the end of this one, which has none.</summary>
    [Theory]
    [InlineData(LiveScreen.Driver, "driver")]
    [InlineData(LiveScreen.Administrator, "admin")]
    public async Task A_person_opens_the_address_of_their_role_with_the_token_in_it(string address, string role)
    {
        await using var screen = await LiveScreen.OpenAsync(_host, address, api.Issuer.Token([role]));

        Assert.False(screen.Ended.IsCompleted);
    }

    private static readonly Dictionary<string, Action<SecurityTokenDescriptor>> Defects = new()
    {
        ["that ended"] = t => t.Expires = DateTime.UtcNow.AddSeconds(-31),
        ["signed by another"] = t => t.SigningCredentials = new(TestIssuer.NewKey(), SecurityAlgorithms.RsaSha256),
        ["that does not say who"] = t => t.Claims.Remove("sub"),
    };

    public static TheoryData<string> EachDefect => ["that did not come", .. Defects.Keys];

    [Theory]
    [MemberData(nameof(EachDefect))]
    public async Task With_no_good_token_nothing_opens(string defect)
    {
        var token = Defects.TryGetValue(defect, out var defective) ? api.Issuer.Token(["driver"], defective) : null;

        (await AskToOpenAsync(_host, LiveScreen.Driver, token)).AssertProblem(HttpStatusCode.Unauthorized,
            "Sign in to do this. If you had signed in, sign in again: your session may have ended.");
    }

    [Theory]
    [InlineData(LiveScreen.Driver, "admin")]
    [InlineData(LiveScreen.Administrator, "driver")]
    public async Task The_address_of_another_role_does_not_open(string address, string role) =>
        (await AskToOpenAsync(_host, address, api.Issuer.Token([role]))).AssertProblem(HttpStatusCode.Forbidden,
            "Your account is not allowed to do this. Use an account with the right role.");

    private const string Page = "https://app.example";

    /// <summary>The host of the suite allows no origin, as the versioned settings; the other allows one page.</summary>
    [Theory]
    [InlineData(false, Page)]
    [InlineData(true, "https://another.example")]
    [InlineData(true, "https://app.example.another.example")]
    [InlineData(true, "http://app.example")]
    [InlineData(true, "null")]
    [InlineData(true, "the one of the API")]
    public async Task The_page_of_another_site_does_not_open_it_with_a_good_token(bool onePageIsAllowed, string origin)
    {
        await using var allowsOne = HostOfThePage();
        var host = onePageIsAllowed ? allowsOne : _host;
        using var client = host.CreateClient();
        if (origin == "the one of the API") origin = client.BaseAddress!.GetLeftPart(UriPartial.Authority);

        (await AskToOpenAsync(host, LiveScreen.Driver, api.Issuer.Token(["driver"]), origin)).AssertProblem(HttpStatusCode.Forbidden,
            "Live updates are not open to the page of another site. Use the page of this platform.");
    }

    [Fact]
    public async Task The_page_of_the_platform_opens_it()
    {
        await using var host = HostOfThePage();

        await using var screen = await LiveScreen.OpenAsync(host, LiveScreen.Driver, api.Issuer.Token(["driver"]), Page);
    }

    private WebApplicationFactory<Program> HostOfThePage() => api.NewHost(b => b.UseSetting("Cors:AllowedOrigins:0", Page)).OnTheWebServer();

    [Theory]
    [InlineData("/api/drivers/me")]
    [InlineData("/api/live/driver/nothing-here")]
    public async Task The_token_in_the_address_is_worth_nothing_at_another_address(string address)
    {
        using var nobody = _host.CreateClient().SignIn(null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.ReadAsync($"{address}?access_token={api.Issuer.Token(["driver"])}")).Status);
    }

    [Fact]
    public async Task The_token_of_the_header_is_the_one_that_counts_when_there_are_two()
    {
        using var client = _host.CreateClient().SignIn("not-a-token");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.ReadAsync($"{LiveScreen.Driver}?access_token={api.Issuer.Token(["driver"])}")).Status);
    }

    /// <summary>A failure of ours, and not a refusal: with 401 the page would send a person with a good token to sign in again (F22).</summary>
    [Fact]
    public async Task With_the_provider_down_and_no_keys_the_answer_is_500_until_it_is_back()
    {
        var issuer = new TestIssuer { Before = TestIssuer.IsDown };
        await using var host = api.NewHost(issuer.Serve).OnTheWebServer();

        (await AskToOpenAsync(host, LiveScreen.Driver, issuer.Token(["driver"]))).AssertProblem(HttpStatusCode.InternalServerError,
            "An error occurred while processing your request");

        issuer.Before = TestIssuer.Works;
        await using var screen = await LiveScreen.OpenAsync(host, LiveScreen.Driver, issuer.Token(["driver"]));
    }

    private const string OnlyOverWebSocket = "Live updates are served only over WebSocket. Open this address as a WebSocket.";

    [Theory]
    [InlineData("GET", LiveScreen.Driver, 400, OnlyOverWebSocket)]
    [InlineData("GET", LiveScreen.Administrator, 400, OnlyOverWebSocket)]
    [InlineData("GET", LiveScreen.Driver + "/negotiate", 400, OnlyOverWebSocket)]
    [InlineData("POST", LiveScreen.Driver + "/negotiate?negotiateVersion=1", 405, "This address does not accept this method")]
    [InlineData("POST", LiveScreen.Driver, 405, "This address does not accept this method")]
    [InlineData("DELETE", LiveScreen.Driver, 405, "This address does not accept this method")]
    public async Task What_is_not_a_WebSocket_opens_nothing(string method, string address, int status, string sentence)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), address);
        // what asks the library for its other two ways
        request.Headers.Add("Accept", "text/event-stream");
        using var client = _host.CreateClient();
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        (await Answer.FromAsync(response)).AssertProblem((HttpStatusCode)status, sentence);
    }

    [Fact]
    public async Task A_WebSocket_at_the_address_of_the_negotiation_does_not_open() =>
        (await AskToOpenAsync(_host, LiveScreen.Driver + "/negotiate", api.Issuer.Token(["driver"]))).AssertProblem(HttpStatusCode.BadRequest, OnlyOverWebSocket);

    /// <summary>The server counts with the clock of the machine, as for the token of a request, and with no tolerance (F23).</summary>
    [Fact]
    public async Task The_connection_ends_with_its_token_and_a_new_token_opens_another()
    {
        var ends = DateTime.UtcNow.AddSeconds(4);
        await using var screen = await LiveScreen.OpenAsync(_host, LiveScreen.Driver, api.Issuer.Token(["driver"], t => t.Expires = ends));
        await using var other = await LiveScreen.OpenAsync(_host, LiveScreen.Driver, api.Issuer.Token(["driver"]));

        await screen.Ended.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        // a token has whole seconds
        Assert.True(DateTime.UtcNow > ends.AddSeconds(-1), "closed before the token ended");
        Assert.False(other.Ended.IsCompleted);
        await using var again = await LiveScreen.OpenAsync(_host, LiveScreen.Driver, api.Issuer.Token(["driver"]));
    }

    /// <summary>What a browser sends to open a WebSocket, by a client that can read the refusal.</summary>
    private static async Task<Answer> AskToOpenAsync(WebApplicationFactory<Program> host, string address, string? token, string? origin = null)
    {
        using var client = host.CreateClient().SignIn(null);
        using var request = new HttpRequestMessage(HttpMethod.Get, token is null ? address : $"{address}?access_token={token}");
        request.Headers.Connection.Add("Upgrade");
        request.Headers.Upgrade.ParseAdd("websocket");
        request.Headers.Add("Sec-WebSocket-Version", "13");
        request.Headers.Add("Sec-WebSocket-Key", Convert.ToBase64String(Guid.NewGuid().ToByteArray()));
        if (origin is not null) request.Headers.Add("Origin", origin);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
        return await Answer.FromAsync(response);
    }
}
