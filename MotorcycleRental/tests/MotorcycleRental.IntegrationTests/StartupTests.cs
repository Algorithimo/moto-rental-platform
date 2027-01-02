using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;
using Microsoft.AspNetCore.TestHost;
using MotorcycleRental.Infrastructure.Data;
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
    public async Task A_time_of_removal_of_zero_stops_the_API_and_names_the_setting()
    {
        await using var host = api.NewHost(b => b.UseSetting("Idempotency:RemoveAfterHours", "0"));

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("Idempotency:RemoveAfterHours", error.Message);
    }

    /// <summary>The database would be made by the migrations at start: that it does not exist after shows that they did not run.</summary>
    [Fact]
    public async Task The_api_does_not_start_with_no_issuer_and_does_not_touch_the_database()
    {
        var name = "untouched_" + Guid.NewGuid().ToString("N");
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("ConnectionStrings:DefaultConnection", new NpgsqlConnectionStringBuilder(api.ConnectionString) { Database = name }.ConnectionString);
            b.UseSetting("Database:MigrateOnStartup", "true");
            b.UseSetting("Authentication:Issuer", "");
        });

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("Authentication:Issuer", error.Message);
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Database
            .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_database WHERE datname = {name}")
            .SingleAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Ready_answers_503_when_a_configured_broker_is_unreachable()
    {
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("Messaging:Provider", "RabbitMQ");
            b.UseSetting("RabbitMQ:HostName", "127.0.0.1");
            b.UseSetting("RabbitMQ:Port", "1");
        });
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await StatusAsync(client, "/health/ready"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/health"));
    }

    [Fact]
    public async Task Swagger_is_served_outside_Development_only_when_its_flag_is_on()
    {
        foreach (var path in new[] { "/swagger/v1/swagger.json", "/swagger/index.html" })
        {
            using var off = await api.Client.GetAsync(path, TestContext.Current.CancellationToken);
            (await Answer.FromAsync(off)).AssertProblem(HttpStatusCode.NotFound, "There is nothing at this address");
        }

        await using var host = api.NewHost(b => b.UseSetting("Swagger:Enabled", "true"));
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/swagger/v1/swagger.json"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/swagger/index.html"));
    }

    [Fact]
    public async Task A_document_that_cannot_be_made_is_answered_500_in_the_shape_of_the_API()
    {
        var log = new RecordedLog();
        await using var host = api.NewHost(b => b
            .UseSetting("Swagger:Enabled", "true")
            .UseSetting("RateLimit:PermitsPerMinute", "1")
            .ConfigureTestServices(services =>
            {
                services.AddSingleton<ILoggerFactory>(log);
                services.Configure<SwaggerGenOptions>(options => options.DocumentFilter<CannotBeMade>());
            }));
        using var client = host.CreateClient();

        using var answer = await client.GetAsync("/swagger/v1/swagger.json", TestContext.Current.CancellationToken);
        (await Answer.FromAsync(answer)).AssertProblem(HttpStatusCode.InternalServerError, "An error occurred while processing your request");
        Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(client, "/swagger/v1/swagger.json"));

        await Eventually.TrueAsync(() => Task.FromResult(log.Entries.Any(e => e.Text.StartsWith("Request completed", StringComparison.Ordinal))), "the entry is written");
        Assert.Single(log.Entries, e => e.Exception?.Message == CannotBeMade.Message);
    }

    private sealed class CannotBeMade : IDocumentFilter
    {
        public const string Message = "the document cannot be made, on purpose";

        public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context) => throw new InvalidOperationException(Message);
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
    public void The_API_only_reads_for_the_open_screens_in_the_background_and_cannot_publish_even_with_a_broker_configured()
    {
        Assert.Equal([typeof(MotorcycleRental.Api.LiveUpdates.LiveUpdatesService)],
            api.HostedServices().Where(type => type.Namespace!.StartsWith("MotorcycleRental", StringComparison.Ordinal)));
        Assert.Null(api.OnHost(services => services.GetService<MotorcycleRental.Application.ExternalServices.IMessagePublisher>()));
    }

    [Fact]
    public async Task Ready_answers_200_when_the_database_and_the_broker_answer()
    {
        var ready = await api.Client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }
}
