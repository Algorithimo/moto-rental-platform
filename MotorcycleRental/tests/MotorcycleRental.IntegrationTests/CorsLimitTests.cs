using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A preflight, the OPTIONS request a browser sends before some calls from another origin, counts against the limit of
/// requests of its address (#232).
/// </summary>
[Collection(ApiCollection.Name)]
public class CorsLimitTests(ApiFixture api)
{
    private const string Allowed = "https://app.example";
    private const string Unknown = "https://evil.example";

    /// <summary>An endpoint that reads nothing from the database.</summary>
    private const string Plans = "/api/rentals/plans";

    private WebApplicationFactory<Program> LimitedHost(int permits, Action<IWebHostBuilder>? configure = null) =>
        api.NewHost(b =>
        {
            b.UseSetting("RateLimit:PermitsPerMinute", permits.ToString(CultureInfo.InvariantCulture));
            b.UseSetting("Cors:AllowedOrigins:0", Allowed);
            configure?.Invoke(b);
        });

    private static Task<HttpResponseMessage> PreflightAsync(
        HttpClient client, string origin = Allowed, string path = Plans, string address = "203.0.113.1") =>
        SendAsync(client, HttpMethod.Options, path, address, origin, ("Access-Control-Request-Method", "GET"));

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string path, string address, string origin, params (string Name, string Value)[] headers)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("X-Forwarded-For", address);
        foreach (var (name, value) in headers) request.Headers.Add(name, value);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpStatusCode> StatusAsync(Task<HttpResponseMessage> sent)
    {
        using var answer = await sent;
        return answer.StatusCode;
    }

    private static async Task SpendAsync(HttpClient client, int preflights)
    {
        for (var i = 0; i < preflights; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, await StatusAsync(PreflightAsync(client)));
        }
    }

    [Theory]
    [InlineData(Allowed)]
    [InlineData(Unknown)]
    public async Task A_preflight_over_the_limit_is_answered_429_whether_its_origin_is_allowed_or_not(string origin)
    {
        await using var host = LimitedHost(permits: 3);
        using var client = host.CreateClient();
        await SpendAsync(client, 3);

        using var refused = await PreflightAsync(client, origin);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        var seconds = refused.Headers.RetryAfter?.Delta?.TotalSeconds;
        Assert.InRange(seconds ?? 0, 1, 60);
        (await Answer.FromAsync(refused)).AssertProblem(HttpStatusCode.TooManyRequests, $"Too many requests. Try again in {seconds} seconds");
    }

    [Theory]
    [InlineData("/api/admin/motorcycles")]
    [InlineData("/health/ready")]
    [InlineData("/health/outbox")]
    [InlineData("/health/charges")]
    [InlineData("/health")]
    [InlineData("/nothing-here")]
    public async Task A_preflight_over_the_limit_is_refused_at_every_address_health_included(string path)
    {
        await using var host = LimitedHost(permits: 3);
        using var client = host.CreateClient();
        await SpendAsync(client, 3);

        Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(PreflightAsync(client, path: path)));
    }

    [Fact]
    public async Task The_answer_of_a_preflight_of_an_allowed_origin_may_be_kept_for_ten_minutes()
    {
        await using var host = LimitedHost(permits: 3);
        using var client = host.CreateClient();

        using var allowed = await PreflightAsync(client);
        using var other = await PreflightAsync(client, Unknown);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (allowed.StatusCode, other.StatusCode));
        Assert.Equal([Allowed], allowed.Headers.GetValues("Access-Control-Allow-Origin"));
        Assert.Equal(["GET"], allowed.Headers.GetValues("Access-Control-Allow-Methods"));
        Assert.True(allowed.Headers.TryGetValues("Access-Control-Max-Age", out var age), "no time to keep the answer");
        Assert.Equal(["600"], age);
        Assert.DoesNotContain(other.Headers, header => header.Key.StartsWith("Access-Control-", StringComparison.Ordinal));
    }

    private static Task<HttpResponseMessage> OrdinaryAsync(HttpClient client, string address = "203.0.113.1") =>
        SendAsync(client, HttpMethod.Get, Plans, address, Allowed);

    [Fact]
    public async Task Preflights_and_ordinary_requests_spend_one_limit()
    {
        await using var host = LimitedHost(permits: 3);
        using var client = host.CreateClient();
        await SpendAsync(client, 3);
        Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(OrdinaryAsync(client)));

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(OrdinaryAsync(client, "203.0.113.2")));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(PreflightAsync(client, address: "203.0.113.2")));
    }

    [Fact]
    public async Task Another_address_is_served_while_the_first_one_is_limited()
    {
        await using var host = LimitedHost(permits: 1);
        using var client = host.CreateClient();
        await SpendAsync(client, 1);
        Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(PreflightAsync(client)));

        Assert.Equal(HttpStatusCode.NoContent, await StatusAsync(PreflightAsync(client, address: "203.0.113.2")));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(OrdinaryAsync(client, "203.0.113.3")));
    }

    [Fact]
    public async Task An_ordinary_request_refused_by_the_limit_still_carries_the_header_of_its_allowed_origin()
    {
        await using var host = LimitedHost(permits: 1);
        using var client = host.CreateClient();
        await SpendAsync(client, 1);

        using var refused = await OrdinaryAsync(client);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.True(refused.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowed), "a browser cannot read the refusal");
        Assert.Equal([Allowed], allowed);
    }

    [Fact]
    public async Task With_the_limit_turned_off_no_preflight_is_refused()
    {
        await using var host = LimitedHost(permits: 0);
        using var client = host.CreateClient();

        await SpendAsync(client, 10);
    }
}
