using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The headers that tell a browser how to protect what it receives (#327).</summary>
[Collection(ApiCollection.Name)]
public class SecurityHeadersTests(ApiFixture api)
{
    private const string Available = "/api/motorcycles/available";

    private const string Policy =
        "default-src 'none'; script-src 'self'; style-src 'self' 'sha256-RL3ie0nH+Lzz2YNqQN83mnU0J1ot4QL7b99vMdIX99w='; img-src 'self' data:; connect-src 'self'; " +
        "base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static void AssertNotGuessed(HttpResponseMessage answer, HttpStatusCode status)
    {
        Assert.Equal(status, answer.StatusCode);
        Assert.True(answer.Headers.TryGetValues("X-Content-Type-Options", out var values), $"no X-Content-Type-Options on the {(int)status}");
        Assert.Equal(["nosniff"], values);
    }

    private static void AssertProtectedPage(HttpResponseMessage answer, HttpStatusCode status, string policy)
    {
        AssertNotGuessed(answer, status);
        Assert.True(answer.Headers.TryGetValues("X-Frame-Options", out var frame), "no anti-framing header");
        Assert.Equal(["DENY"], frame);
        Assert.True(answer.Headers.TryGetValues("Content-Security-Policy", out var values), "no Content-Security-Policy");
        Assert.Equal([policy], values);
    }

    [Fact]
    public async Task A_successful_answer_says_its_type_is_not_to_be_guessed()
    {
        using var answer = await api.Client.GetAsync(Available, Cancel);

        AssertNotGuessed(answer, HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_refusal_says_it_too()
    {
        using var invalid = await api.Client.PostAsJsonAsync("/api/admin/motorcycles", new { }, Cancel);
        using var missing = await api.Client.GetAsync("/nothing-here", Cancel);

        AssertNotGuessed(invalid, HttpStatusCode.BadRequest);
        AssertNotGuessed(missing, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task An_answer_that_ends_before_the_endpoint_says_it_too()
    {
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("RateLimit:PermitsPerMinute", "4");
            b.UseSetting("Cors:AllowedOrigins:0", "https://app.example");
        });
        using var client = host.CreateClient();
        var token = client.DefaultRequestHeaders.Authorization;

        using var health = await client.GetAsync("/health", Cancel);
        using var tooLarge = await client.PostAsync(
            "/api/admin/motorcycles", new StringContent(new string(' ', 70_000), Encoding.UTF8, "application/json"), Cancel);
        using var unknown = await client.SignIn(null).GetAsync(Available, Cancel);
        client.DefaultRequestHeaders.Authorization = token;
        using var asked = new HttpRequestMessage(HttpMethod.Options, Available);
        asked.Headers.Add("Origin", "https://app.example");
        asked.Headers.Add("Access-Control-Request-Method", "GET");
        using var preflight = await client.SendAsync(asked, Cancel);
        using var fourth = await client.GetAsync("/nothing-here", Cancel);
        using var overTheLimit = await client.GetAsync("/nothing-here", Cancel);

        AssertNotGuessed(health, HttpStatusCode.OK);
        AssertNotGuessed(tooLarge, HttpStatusCode.RequestEntityTooLarge);
        AssertNotGuessed(unknown, HttpStatusCode.Unauthorized);
        AssertNotGuessed(preflight, HttpStatusCode.NoContent);
        AssertNotGuessed(overTheLimit, HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task A_failure_of_the_api_says_it_too()
    {
        // keys of the provider that cannot be read are answered 500 by the error middleware
        var issuer = new TestIssuer { Before = TestIssuer.IsDown };
        await using var host = api.NewHost(b => issuer.Serve(b));
        using var client = host.CreateClient().SignIn(issuer.Token(["admin", "driver"]));

        using var failed = await client.GetAsync(Available, Cancel);

        AssertNotGuessed(failed, HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task A_redirect_to_https_says_it_too()
    {
        await using var host = api.NewHost(b => b.UseSetting("https_port", "443"));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var redirect = await client.GetAsync(Available, Cancel);

        AssertNotGuessed(redirect, HttpStatusCode.TemporaryRedirect);
    }

    [Theory]
    [InlineData("/swagger", HttpStatusCode.MovedPermanently)]
    [InlineData("/swagger/index.html", HttpStatusCode.OK)]
    [InlineData("/swagger/index.js", HttpStatusCode.OK)]
    [InlineData("/swagger/oauth2-redirect.html", HttpStatusCode.OK)]
    public async Task The_page_of_swagger_and_its_files_are_protected(string address, HttpStatusCode status)
    {
        await using var host = api.NewHost(b => b.UseSetting("Swagger:Enabled", "true"));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var answer = await client.GetAsync(address, Cancel);

        AssertProtectedPage(answer, status, Policy);
    }

    [Fact]
    public async Task The_policy_lets_the_page_ask_the_provider_for_a_token()
    {
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("Swagger:Enabled", "true");
            b.UseSetting("Swagger:AuthorizationUrl", "http://localhost:8180/realms/moto-rental/protocol/openid-connect/auth");
            b.UseSetting("Swagger:TokenUrl", "http://localhost:8180/realms/moto-rental/protocol/openid-connect/token");
        });
        using var client = host.CreateClient();

        using var page = await client.GetAsync("/swagger/index.html", Cancel);

        AssertProtectedPage(page, HttpStatusCode.OK,
            Policy.Replace("connect-src 'self';", "connect-src 'self' http://localhost:8180;"));
    }
}
