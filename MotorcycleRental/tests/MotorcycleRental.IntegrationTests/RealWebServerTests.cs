using System.Net;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

[Collection(ApiCollection.Name)]
public class RealWebServerTests(ApiFixture api)
{
    [Fact]
    public async Task Two_hosts_on_the_real_web_server_run_at_the_same_time()
    {
        await using var one = api.NewHost(_ => { }).OnTheWebServer();
        await using var other = api.NewHost(_ => { }).OnTheWebServer();
        using var first = one.CreateClient();
        using var second = other.CreateClient();

        Assert.NotEqual(first.BaseAddress!.Port, second.BaseAddress!.Port);
        foreach (var client in new[] { first, second })
        {
            using var answer = await client.GetAsync("/health", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        }
    }
}
