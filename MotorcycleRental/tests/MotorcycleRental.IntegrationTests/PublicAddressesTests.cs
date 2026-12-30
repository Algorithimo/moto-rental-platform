using System.Net;
using Microsoft.AspNetCore.Hosting;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What stays open to who did not sign in (#28), and what the browser asks before it sends a token.</summary>
[Collection(ApiCollection.Name)]
public class PublicAddressesTests(ApiFixture api)
{
    [Theory]
    [InlineData("/health")]
    [InlineData("/health/ready")]
    [InlineData("/api/rentals/plans")]
    [InlineData("/swagger/index.html")]
    [InlineData("/swagger/v1/swagger.json")]
    public async Task A_public_address_answers_with_no_token_and_with_a_bad_one_and_does_not_ask_the_provider(string address)
    {
        var issuer = new TestIssuer();
        await using var host = api.NewHost(b => issuer.Serve(b.UseSetting("Swagger:Enabled", "true")));
        using var client = host.CreateClient();

        foreach (var token in new[] { null, issuer.Token(["admin"], t => t.Expires = DateTime.UtcNow.AddHours(-1)), "not-a-token" })
        {
            using var answer = await client.SignIn(token).GetAsync(address, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        }
        Assert.Empty(issuer.Calls);
    }

    [Fact]
    public async Task The_browser_asks_permission_with_no_token_and_can_read_the_refusal()
    {
        await using var host = api.NewHost(b => b.UseSetting("Cors:AllowedOrigins:0", "https://app.example"));
        using var client = host.CreateClient().SignIn(null);
        client.DefaultRequestHeaders.Add("Origin", "https://app.example");

        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/rentals");
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        using var permission = await client.SendAsync(preflight, TestContext.Current.CancellationToken);
        using var refusal = await client.PostAsync("/api/rentals", null, TestContext.Current.CancellationToken);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.Unauthorized), (permission.StatusCode, refusal.StatusCode));
        Assert.Contains("authorization", Assert.Single(permission.Headers.GetValues("Access-Control-Allow-Headers")));
        Assert.Equal(["https://app.example"], refusal.Headers.GetValues("Access-Control-Allow-Origin"));
    }
}
