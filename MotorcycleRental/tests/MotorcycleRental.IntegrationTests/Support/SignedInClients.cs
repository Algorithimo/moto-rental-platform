using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The API for the tests that are not about who calls: each client carries a token of a person with both roles. A wrong
/// role does not show here, and that is on purpose: AuthorizationMatrixTests uses tokens of one role.
/// </summary>
public sealed class SignedInClients(TestIssuer issuer) : WebApplicationFactory<Program>
{
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.SignIn(issuer.Token(["admin", "driver"]));
    }
}

public static class SignedInClient
{
    /// <summary>The token of the next requests of this client; null for somebody who did not sign in.</summary>
    public static HttpClient SignIn(this HttpClient client, string? token)
    {
        client.DefaultRequestHeaders.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
