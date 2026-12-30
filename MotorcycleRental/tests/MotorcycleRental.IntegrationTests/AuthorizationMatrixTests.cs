using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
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

    // what a caller receives: "yes" is what the endpoint answers to somebody with both roles
    private const string Yes = "yes", NotSignedIn = "401", WrongRole = "403";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Method, address, no token, driver, administrator.</summary>
    public static TheoryData<string, string, string, string, string> Matrix => new()
    {
        { "GET", "/health", Yes, Yes, Yes },
        { "GET", "/health/ready", Yes, Yes, Yes },
        { "GET", "/api/rentals/plans", Yes, Yes, Yes },
        { "GET", "/health/outbox", NotSignedIn, WrongRole, Yes },
        { "GET", "/api/admin/motorcycles", NotSignedIn, WrongRole, Yes },
        { "GET", "/api/admin/motorcycles/{id}", NotSignedIn, WrongRole, Yes },
        { "POST", "/api/admin/motorcycles", NotSignedIn, WrongRole, Yes },
        { "PUT", "/api/admin/motorcycles/{id}/plate", NotSignedIn, WrongRole, Yes },
        { "DELETE", "/api/admin/motorcycles/{id}", NotSignedIn, WrongRole, Yes },
        { "GET", "/api/admin/notifications", NotSignedIn, WrongRole, Yes },
        { "GET", "/api/motorcycles/available", NotSignedIn, Yes, Yes },
        { "POST", "/api/drivers", NotSignedIn, Yes, WrongRole },
        { "POST", "/api/drivers/{id}/cnh-image", NotSignedIn, Yes, WrongRole },
        { "GET", "/api/drivers/{id}", NotSignedIn, Yes, Yes },
        { "GET", "/api/drivers/by-identifier/{identifier}", NotSignedIn, Yes, Yes },
        { "POST", "/api/rentals", NotSignedIn, Yes, WrongRole },
        { "POST", "/api/rentals/{id}/simulate-return", NotSignedIn, Yes, WrongRole },
        { "POST", "/api/rentals/{id}/return", NotSignedIn, Yes, WrongRole },
        { "GET", "/api/rentals/{id}", NotSignedIn, Yes, Yes },
        { "GET", "/api/rentals/driver/{driverId}", NotSignedIn, Yes, Yes },
    };

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Each_row(string method, string address, string noToken, string driver, string administrator)
    {
        var expected = await StatusAsync(api.Client, method, address);

        foreach (var (who, roles, answer) in new[] { ("nobody", null, noToken), ("driver", new[] { "driver" }, driver), ("administrator", ["admin"], administrator) })
        {
            using var client = api.NewClient().SignIn(roles is null ? null : api.Issuer.Token(roles));

            Assert.Equal((who, answer == Yes ? expected : answer), (who, await StatusAsync(client, method, address)));
        }
    }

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
        else if (address.EndsWith("cnh-image", StringComparison.Ordinal)) request.Content = new MultipartFormDataContent { { new StringContent("x"), "other" } };
        else if (method is "POST" or "PUT") request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return ((int)response.StatusCode).ToString();
    }
}
