using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Infrastructure;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>What the infrastructure registers for each way of signing in to the database. Nothing here connects.</summary>
public class DatabaseSignInRegistrationTests
{
    private static ServiceProvider Infrastructure(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value))
            .Build();

        return new ServiceCollection().AddLogging().AddInfrastructure(configuration).BuildServiceProvider();
    }

    [Fact]
    public void With_the_password_no_token_provider_is_registered()
    {
        using var services = Infrastructure(("ConnectionStrings:DefaultConnection", "Host=database;Username=app;Password=x"));

        Assert.Null(services.GetService<IDatabaseTokenProvider>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("00000000-0000-0000-0000-000000000001")]
    public void With_a_managed_identity_the_token_comes_from_the_identity_of_the_platform(string? clientId)
    {
        (string, string)[] settings = [("ConnectionStrings:DefaultConnection", "Host=database;Username=app"), ("Database:Authentication", "ManagedIdentity")];
        using var services = Infrastructure(clientId is null ? settings : [.. settings, ("AZURE_CLIENT_ID", clientId)]);

        var tokens = services.GetRequiredService<IDatabaseTokenProvider>();

        Assert.Equal("ManagedIdentityDatabaseTokenProvider", tokens.GetType().Name);
    }
}
