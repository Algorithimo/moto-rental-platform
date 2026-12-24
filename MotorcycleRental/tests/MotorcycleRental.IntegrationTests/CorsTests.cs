using Microsoft.AspNetCore.Hosting;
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

    [Fact]
    public async Task A_simple_request_from_any_origin_gets_no_allow_header_by_default()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", "https://evil.example");

        using var answer = await api.Client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.True(answer.IsSuccessStatusCode);
        Assert.False(answer.Headers.TryGetValues(AllowOrigin, out var allowed), $"{AllowOrigin}: {string.Join(", ", allowed ?? [])}");
    }

    [Fact]
    public async Task A_listed_origin_is_allowed_and_only_it()
    {
        await using var host = api.NewHost(b => b.UseSetting("Cors:AllowedOrigins:0", "https://app.example"));
        using var client = host.CreateClient();

        using var listed = await PreflightAsync(client, "https://app.example");
        using var other = await PreflightAsync(client, "https://evil.example");

        Assert.True(listed.Headers.TryGetValues(AllowOrigin, out var allowed), $"no {AllowOrigin} for the listed origin");
        Assert.Equal(["https://app.example"], allowed);
        Assert.False(other.Headers.Contains(AllowOrigin));
    }
}
