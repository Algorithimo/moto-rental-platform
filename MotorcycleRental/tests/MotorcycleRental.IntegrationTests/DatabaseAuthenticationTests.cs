using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// How the API signs in to the database when the setting "Database:Authentication" is ManagedIdentity: the
/// connection string has no password, and the password of a connection is what the token provider returns.
/// The provider of the tests returns the password of the container in the place of a token.
/// </summary>
[Collection(ApiCollection.Name)]
public class DatabaseAuthenticationTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private sealed class FixedToken(string token) : IDatabaseTokenProvider
    {
        public int Asked;

        public ValueTask<string> GetTokenAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Asked);
            return ValueTask.FromResult(token);
        }
    }

    private string PasswordOfTheDatabase => new NpgsqlConnectionStringBuilder(api.ConnectionString).Password!;

    private WebApplicationFactory<Program> HostThatSignsInWith(IDatabaseTokenProvider tokens)
    {
        var withoutPassword = new NpgsqlConnectionStringBuilder(api.ConnectionString) { Password = null };
        Assert.DoesNotContain("Password", withoutPassword.ConnectionString, StringComparison.OrdinalIgnoreCase);

        return api.NewHost(b =>
        {
            b.UseSetting("ConnectionStrings:DefaultConnection", withoutPassword.ConnectionString);
            b.UseSetting("Database:Authentication", "ManagedIdentity");
            b.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDatabaseTokenProvider>();
                services.AddSingleton(tokens);
            });
        });
    }

    private static async Task<HttpStatusCode> ReadyAsync(HttpClient client) =>
        (await client.GetAsync("/health/ready", TestContext.Current.CancellationToken)).StatusCode;

    [Fact]
    public async Task With_a_managed_identity_the_password_of_the_connection_is_the_token_of_the_provider()
    {
        var tokens = new FixedToken(PasswordOfTheDatabase);
        await using var host = HostThatSignsInWith(tokens);
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.OK, await ReadyAsync(client));

        var created = await client.RegisterMotorcycleAsync(plate: "ABC1D23", year: 2024);
        Assert.Equal(HttpStatusCode.OK, created.Status);

        var listed = await client.ReadAsync("/api/admin/motorcycles");
        Assert.Equal(HttpStatusCode.OK, listed.Status);
        Assert.Equal("ABC1D23", Assert.Single(listed.Data.GetProperty("motorcycles").EnumerateArray()).GetProperty("plate").GetString());
        Assert.True(tokens.Asked > 0, "the token provider was never asked");
    }

    [Fact]
    public async Task With_a_managed_identity_a_token_the_database_refuses_leaves_the_API_not_ready()
    {
        await using var host = HostThatSignsInWith(new FixedToken("not-the-password-" + Guid.NewGuid().ToString("N")));
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await ReadyAsync(client));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task An_unknown_way_of_signing_in_to_the_database_stops_the_start_and_names_the_accepted_ones()
    {
        await using var host = api.NewHost(b => b.UseSetting("Database:Authentication", "Certificate"));

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("Database:Authentication", error.ToString());
        Assert.Contains("Password, ManagedIdentity", error.ToString());
    }
}
