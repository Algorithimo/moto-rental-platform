using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>Which origins a browser may call the API from. The list is a setting, empty in the versioned settings.</summary>
[Collection(ApiCollection.Name)]
public class CorsTests(ApiFixture api)
{
    private const string AllowOrigin = "Access-Control-Allow-Origin";

    private static async Task<HttpResponseMessage> PreflightAsync(HttpClient client, string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/admin/motorcycles");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "DELETE");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_preflight_from_an_unknown_origin_gets_no_allow_header()
    {
        using var answer = await PreflightAsync(api.Client, "https://evil.example");

        Assert.False(answer.Headers.TryGetValues(AllowOrigin, out var allowed), $"{AllowOrigin}: {string.Join(", ", allowed ?? [])}");
    }
}
