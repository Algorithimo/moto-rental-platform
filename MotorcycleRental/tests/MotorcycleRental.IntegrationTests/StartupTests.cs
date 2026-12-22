using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Messaging;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>How the API starts in an environment that is not the machine of a developer.</summary>
[Collection(ApiCollection.Name)]
public class StartupTests(ApiFixture api)
{
    // A port where nothing listens. The short timeout keeps the test fast.
    private const string DatabaseThatDoesNotAnswer = "Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2";

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, string path) =>
        (await client.GetAsync(path, TestContext.Current.CancellationToken)).StatusCode;

    [Fact]
    public async Task Live_and_ready_answer_200_when_the_database_answers()
    {
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(api.Client, "/health"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(api.Client, "/health/ready"));
    }

    [Fact]
    public async Task Ready_answers_503_when_the_database_is_unreachable_and_live_still_answers_200()
    {
        await using var host = api.NewHost(b => b.UseSetting("ConnectionStrings:DefaultConnection", DatabaseThatDoesNotAnswer));
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await StatusAsync(client, "/health/ready"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/health"));
    }

    [Fact]
    public async Task Ready_answers_503_when_a_configured_broker_is_unreachable()
    {
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("Messaging:Provider", "RabbitMQ");
            b.UseSetting("RabbitMQ:HostName", "127.0.0.1");
            b.UseSetting("RabbitMQ:Port", "1");
            // The consumer stops the whole host when it cannot connect (a known hurdle); this test is about the check.
            b.ConfigureTestServices(services =>
            {
                foreach (var consumer in services.Where(d => d.ImplementationType == typeof(MotorcycleEventConsumer)).ToList())
                    services.Remove(consumer);
            });
        });
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await StatusAsync(client, "/health/ready"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/health"));
    }

    [Fact]
    public async Task Swagger_is_served_outside_Development_only_when_its_flag_is_on()
    {
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(api.Client, "/swagger/v1/swagger.json"));

        await using var host = api.NewHost(b => b.UseSetting("Swagger:Enabled", "true"));
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/swagger/v1/swagger.json"));
    }

    [Fact]
    public async Task An_unknown_messaging_provider_stops_the_start_and_names_the_accepted_ones()
    {
        await using var host = api.NewHost(b => b.UseSetting("Messaging:Provider", "Pigeon"));

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("Messaging:Provider", error.ToString());
        Assert.Contains("None, RabbitMQ", error.ToString());
    }

    [Fact]
    public async Task The_cutoff_year_of_the_notifications_comes_from_the_settings()
    {
        var byDefault = api.OnHost(services => services.GetRequiredService<MotorcycleRental.Application.Notifications.MotorcycleNotificationSettings>());
        await using var host = api.NewHost(b => b.UseSetting("Notifications:CutoffYear", "2023"));
        var configured = host.Services.GetRequiredService<MotorcycleRental.Application.Notifications.MotorcycleNotificationSettings>();

        Assert.Equal(2024, byDefault.CutoffYear);
        Assert.Equal(2023, configured.CutoffYear);
    }

    [Fact]
    public async Task The_schema_is_created_by_the_migrations_at_start_when_asked()
    {
        var emptyDatabase = new NpgsqlConnectionStringBuilder(api.ConnectionString) { Database = "startup_" + Guid.NewGuid().ToString("N") };
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("ConnectionStrings:DefaultConnection", emptyDatabase.ConnectionString);
            b.UseSetting("Database:MigrateOnStartup", "true");
        });
        using var client = host.CreateClient();

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var applied = (await db.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken)).ToList();

        Assert.NotEmpty(applied);
        Assert.Equal(db.Database.GetMigrations().ToList(), applied);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/health/ready"));
    }
}

/// <summary>The readiness of the API when a broker is configured and answers.</summary>
[Collection(ApiWithBrokerCollection.Name)]
public class StartupWithBrokerTests(ApiWithBrokerFixture api)
{
    [Fact]
    public async Task Ready_answers_200_when_the_database_and_the_broker_answer()
    {
        var ready = await api.Client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }
}
