using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The answer says how long the request spent in the application, for the measurement of NFR-16.</summary>
[Collection(ApiCollection.Name)]
public class ServerTimingTests(ApiFixture api)
{
    [Theory]
    [InlineData("/health", HttpStatusCode.OK)]
    [InlineData("/api/rentals/plans", HttpStatusCode.OK)]
    [InlineData("/api/drivers/11111111-1111-1111-1111-111111111111", HttpStatusCode.NotFound)]
    [InlineData("/no-such-address", HttpStatusCode.NotFound)]
    public async Task A_request_is_answered_with_the_time_it_spent_in_the_application(string path, HttpStatusCode status)
    {
        using var response = await api.Client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(status, response.StatusCode);
        var value = Assert.Single(response.Headers.GetValues("Server-Timing"));
        var match = Regex.Match(value, @"^app;dur=(\d+\.\d+)$");
        Assert.True(match.Success, value);
        Assert.InRange(double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), 0, 60_000);
    }
    [Theory]
    [InlineData("/swagger/v1/swagger.json")]
    [InlineData("/swagger/index.html")]
    public async Task The_document_and_its_page_are_answered_with_the_time_too(string path)
    {
        await using var host = api.NewHost(b => b.UseSetting("Swagger:Enabled", "true"));
        using var client = host.CreateClient();

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches(@"^app;dur=\d+\.\d+$", Assert.Single(response.Headers.GetValues("Server-Timing")));
    }
}
