using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// Who may do what (#28): the matrix of the plan, one row for each endpoint, asked with no token and with a token of
/// each role alone.
/// </summary>
[Collection(ApiCollection.Name)]
public class AuthorizationMatrixTests(ApiFixture api) : IAsyncLifetime
{
    private const string UnknownId = "11111111-1111-1111-1111-111111111111";

    // The other statuses are of the endpoint itself: 404 for an id nobody has, 400 for a body with nothing in it.
    // They are written here and not asked of the API, which would agree with itself when it refuses everybody
    private const string NotSignedIn = "401", WrongRole = "403";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Method, address, no token, driver, administrator.</summary>
    public static TheoryData<string, string, string, string, string> Matrix => new()
    {
        { "GET", "/health", "200", "200", "200" },
        { "GET", "/health/ready", "200", "200", "200" },
        { "GET", "/api/rentals/plans", "200", "200", "200" },
        { "GET", "/health/outbox", NotSignedIn, WrongRole, "200" },
        { "GET", "/health/charges", NotSignedIn, WrongRole, "200" },
        // A token gives nothing here: the signature says who calls, and this request has none
        { "POST", "/api/webhooks/payments", "400", "400", "400" },
        { "GET", "/api/admin/motorcycles", NotSignedIn, WrongRole, "200" },
        { "GET", "/api/admin/motorcycles/{id}", NotSignedIn, WrongRole, "404" },
        { "POST", "/api/admin/motorcycles", NotSignedIn, WrongRole, "400" },
        { "PUT", "/api/admin/motorcycles/{id}/plate", NotSignedIn, WrongRole, "400" },
        { "DELETE", "/api/admin/motorcycles/{id}", NotSignedIn, WrongRole, "404" },
        { "GET", "/api/admin/notifications", NotSignedIn, WrongRole, "200" },
        { "GET", "/api/motorcycles/available", NotSignedIn, "200", "200" },
        { "POST", "/api/drivers", NotSignedIn, "400", WrongRole },
        { "POST", "/api/drivers/{id}/cnh-image", NotSignedIn, "400", WrongRole },
        { "GET", "/api/drivers/{id}/cnh-image", NotSignedIn, "404", "404" },
        { "GET", "/api/drivers/me", NotSignedIn, "404", WrongRole },
        { "GET", "/api/drivers/{id}", NotSignedIn, "404", "404" },
        { "GET", "/api/drivers/by-identifier/{identifier}", NotSignedIn, "404", "404" },
        { "POST", "/api/rentals", NotSignedIn, "400", WrongRole },
        { "POST", "/api/rentals/{id}/simulate-return", NotSignedIn, "400", WrongRole },
        { "POST", "/api/rentals/{id}/return", NotSignedIn, "400", WrongRole },
        { "GET", "/api/rentals/{id}", NotSignedIn, "404", "404" },
        { "GET", "/api/rentals/driver/{driverId}", NotSignedIn, "404", "404" },
        // 400: what is asked here is not a WebSocket. Who may open one is in LiveAccessTests
        { "GET", "/api/live/driver", NotSignedIn, "400", WrongRole },
        { "GET", "/api/live/driver/negotiate", NotSignedIn, "400", WrongRole },
        { "GET", "/api/live/administrator", NotSignedIn, WrongRole, "400" },
        { "GET", "/api/live/administrator/negotiate", NotSignedIn, WrongRole, "400" },
    };

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Each_row(string method, string address, string noToken, string driver, string administrator)
    {
        foreach (var (who, roles, answer) in new[] { ("nobody", null, noToken), ("driver", new[] { "driver" }, driver), ("administrator", ["admin"], administrator) })
        {
            using var client = api.NewClient().SignIn(roles is null ? null : api.Issuer.Token(roles));

            Assert.Equal((who, answer), (who, await StatusAsync(client, method, address)));
        }
    }

    [Fact]
    public void Every_endpoint_has_a_row()
    {
        Assert.Equal(Rows(), api.OnHost(EndpointsOf));
    }

    /// <summary>The comparison above sees an endpoint that nobody put in the matrix.</summary>
    [Fact]
    public async Task An_endpoint_with_no_row_is_seen()
    {
        await using var host = HostWithAnEndpointNobodyMarked();

        Assert.Equal(["GET /unmarked"], EndpointsOf(host.Services).Except(Rows()));
    }

    [Fact]
    public async Task An_endpoint_with_no_mark_asks_for_a_signed_in_caller()
    {
        await using var host = HostWithAnEndpointNobodyMarked();
        using var client = host.CreateClient();

        Assert.Equal("200", await StatusAsync(client.SignIn(api.Issuer.Token(roles: null)), "GET", "/unmarked"));
        Assert.Equal(NotSignedIn, await StatusAsync(client.SignIn(null), "GET", "/unmarked"));
    }

    private WebApplicationFactory<Program> HostWithAnEndpointNobodyMarked() => api.NewHost(b => b.ConfigureTestServices(services =>
        services.AddControllers().AddApplicationPart(typeof(UnmarkedController).Assembly)));

    private static IEnumerable<string> Rows() => Matrix.Select(row => $"{row.Data.Item1} {row.Data.Item2}").Order(StringComparer.Ordinal);

    /// <summary>The endpoints a host really has. A health check accepts any method, so it names none: GET stands for them.</summary>
    private static IEnumerable<string> EndpointsOf(IServiceProvider host) => host.GetRequiredService<EndpointDataSource>().Endpoints
        .OfType<RouteEndpoint>()
        .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
            .Select(method => $"{method} /{e.RoutePattern.RawText!.TrimStart('/')}"))
        .Order(StringComparer.Ordinal);

    /// <summary>
    /// Routing answers the first four with none of the marks of the endpoint, so any role is told. The type of a JSON
    /// body is looked at by the endpoint, after its mark.
    /// </summary>
    [Theory]
    [InlineData("GET", "/api/nothing-here", null, "404", "404")]
    [InlineData("PATCH", "/api/admin/motorcycles", null, "405", "405")]
    [InlineData("PATCH", "/api/rentals", null, "405", "405")]
    [InlineData("POST", "/api/drivers/{id}/cnh-image", "application/json", "415", "415")]
    [InlineData("POST", "/api/admin/motorcycles", "text/plain", WrongRole, "415")]
    [InlineData("POST", "/api/rentals", "text/plain", "415", WrongRole)]
    public async Task What_no_endpoint_takes_is_told_only_to_who_signed_in(string method, string address, string? type, string driver, string administrator)
    {
        foreach (var (roles, answer) in new[] { (null, NotSignedIn), (new[] { "driver" }, driver), (["admin"], administrator) })
        {
            using var client = api.NewClient().SignIn(roles is null ? null : api.Issuer.Token(roles));

            Assert.Equal(answer, await StatusAsync(client, method, address, type));
        }
    }

    [Fact]
    public async Task An_administrator_does_not_sign_up_as_a_driver()
    {
        using var client = api.NewClient().SignIn(api.Issuer.Token(["admin"]));

        var answer = await client.SignUpDriverAsync();

        Assert.Equal(HttpStatusCode.Forbidden, answer.Status);
        Assert.Equal(0, await api.OnDatabaseAsync(db => Task.FromResult(db.Drivers.Count())));
    }

    /// <summary>The request has the type of content the endpoint takes and nothing in it, so what reaches it changes nothing.</summary>
    private static async Task<string> StatusAsync(HttpClient client, string method, string address, string? type = null)
    {
        var path = System.Text.RegularExpressions.Regex.Replace(address, @"\{[^}]+\}", UnknownId);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (type is not null) request.Content = new StringContent("{}", Encoding.UTF8, type);
        else if (method == "POST" && address.EndsWith("cnh-image", StringComparison.Ordinal)) request.Content = new MultipartFormDataContent { { new StringContent("x"), "other" } };
        else if (method is "POST" or "PUT") request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
    }
}

/// <summary>An endpoint only the tests have, written by somebody who forgot to say who may call it.</summary>
[Route("unmarked")]
public class UnmarkedController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok();
}
