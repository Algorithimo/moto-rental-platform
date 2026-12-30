using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>Who floods the API with tokens that are not good is stopped by the limits, before a token is read (#28).</summary>
[Collection(ApiCollection.Name)]
public class LimitsAndTokensTests(ApiFixture api)
{
    [Fact]
    public async Task The_limits_of_requests_and_of_size_come_before_the_token()
    {
        var issuer = new TestIssuer();
        await using var host = api.NewHost(b => issuer.Serve(b.UseSetting("RateLimit:PermitsPerMinute", "2")));
        using var client = host.CreateClient().SignIn(issuer.Token(["admin"], t => t.Issuer = "https://issuer.test/realms/another"));

        async Task<HttpStatusCode> SendAsync(string body)
        {
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var answer = await client.PostAsync("/api/admin/motorcycles", content, TestContext.Current.CancellationToken);
            return answer.StatusCode;
        }

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await SendAsync(new string(' ', 64 * 1024 + 1)));
        Assert.Empty(issuer.Calls);
        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync("{}"));
        var calls = issuer.Calls.Count;
        Assert.Equal(HttpStatusCode.TooManyRequests, await SendAsync("{}"));
        Assert.Equal(calls, issuer.Calls.Count);
    }
}
