using System.Globalization;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Storage;
using Testcontainers.PostgreSql;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The API in memory against a PostgreSQL container and an emulator of the storage in another, started once for the
/// suite. The database is created by the migrations; the broker and the clock are replaced.
/// </summary>
public class ApiFixture : IAsyncLifetime
{
    public static readonly DateTime Today = new(2030, 6, 10);

    // The secret is made at each run: the one of the library is "postgres", which a search finds everywhere
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").WithPassword(Guid.NewGuid().ToString("N")).Build();
    // The account and the key live for one run. The emulator turns its public default account off when it is given another.
    private const string StorageAccount = "suite";
    private static readonly string StorageKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));

    // the image of the Compose file
    private readonly IContainer _storage = new ContainerBuilder("mcr.microsoft.com/azure-storage/azurite:3.38.0")
        .WithCommand("azurite-blob", "--blobHost", "0.0.0.0", "--disableTelemetry")
        .WithEnvironment("AZURITE_ACCOUNTS", $"{StorageAccount}:{StorageKey}")
        .WithPortBinding(10000, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(10000))
        .Build();

    private WebApplicationFactory<Program>? _factory;

    protected IServiceProvider Services => _factory!.Services;

    /// <summary>The identity provider of every host of the suite.</summary>
    public TestIssuer Issuer { get; } = new();

    /// <summary>What the events of the payment provider are signed with, in every host of the suite.</summary>
    public string WebhookSecret { get; } = SignedEvents.NewSecret();

    /// <summary>The client of the tests that are not about who calls: a person with both roles.</summary>
    public HttpClient Client { get; private set; } = null!;

    /// <summary>Another client of the host of the suite, for a test that changes who is signed in.</summary>
    public HttpClient NewClient() => _factory!.CreateClient();

    /// <summary>
    /// A client of person number <paramref name="number"/>, on the host of the suite or on another. Person 1 is the one
    /// of <see cref="Client"/>. With both roles when none is named: a test about a role or an owner names them.
    /// </summary>
    public HttpClient Person(int number, WebApplicationFactory<Program>? host = null, params string[] roles) =>
        (host ?? _factory!).CreateClient().SignIn(Issuer.Token(roles is [] ? ["admin", "driver"] : roles, subject: TestIssuer.Person(number)));

    /// <summary>A client of person number <paramref name="number"/> who has the role of a driver and no other.</summary>
    public HttpClient DriverNumber(int number) => Person(number, roles: "driver");

    public string ConnectionString => _postgres.GetConnectionString();

    /// <summary>The address has an IP and no name: with a name and a random port the client would not find the account in the path.</summary>
    public string StorageConnectionString => $"DefaultEndpointsProtocol=http;AccountName={StorageAccount};AccountKey={StorageKey};"
        + $"BlobEndpoint=http://{_storage.Hostname}:{_storage.GetMappedPublicPort(10000)}/{StorageAccount};";

    /// <summary>The container of the photos as somebody beside the API sees it.</summary>
    public BlobContainerClient Photos => new(StorageConnectionString, BlobStorageService.ContainerName);

    /// <summary>The names stored under the folder of the driver, or of every driver.</summary>
    public async Task<List<string>> PhotosOfAsync(Guid? driver = null)
    {
        if (!await Photos.ExistsAsync(TestContext.Current.CancellationToken)) return [];
        return await Photos.GetBlobsAsync(BlobTraits.None, BlobStates.None, $"cnh/{driver}", TestContext.Current.CancellationToken)
            .Select(blob => blob.Name).ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Takes every photo out, for a test that looks at the whole container.</summary>
    public async Task EmptyStorageAsync()
    {
        foreach (var name in await PhotosOfAsync()) await Photos.DeleteBlobAsync(name, cancellationToken: TestContext.Current.CancellationToken);
    }

    private void UseStorage(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:Provider", "AzureBlob");
        builder.UseSetting("Storage:ConnectionString", StorageConnectionString);
    }

    /// <summary>Reads something from the services of the host of the suite.</summary>
    public T OnHost<T>(Func<IServiceProvider, T> read) => read(Services);

    /// <summary>
    /// Another host of the API, for a test about how it starts: the same database, no broker, and the settings the
    /// test adds. The caller disposes it.
    /// </summary>
    public WebApplicationFactory<Program> NewHost(Action<IWebHostBuilder> configure) =>
        new SignedInClients(Issuer).WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
            UseStorage(builder);
            Issuer.Serve(builder);
            builder.UseSetting("Payments:Webhook:Secret", WebhookSecret);
            builder.UseSetting("Messaging:Provider", "None");
            builder.UseSetting("RateLimit:PermitsPerMinute", "0");
            configure(builder);
        });

    /// <summary>The API at an instant, in the time zone of the clock that its start registered.</summary>
    public WebApplicationFactory<Program> HostAt(string instant, string? zone = null) => NewHost(b =>
    {
        if (zone is not null) b.UseSetting("Business:TimeZone", zone);
        b.ConfigureTestServices(services =>
        {
            var registered = services.Single(s => s.ServiceType == typeof(TimeProvider)).ImplementationInstance as TimeProvider;
            Assert.True(registered is not null, "The API is expected to register its clock as an instance: this test reads the time zone from it");
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedClock(DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture), registered.LocalTimeZone));
        });
    });

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _storage.StartAsync(), StartBrokerAsync());

        _factory = new SignedInClients(Issuer).WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres.GetConnectionString());
            UseStorage(builder);
            Issuer.Serve(builder);
            builder.UseSetting("Payments:Webhook:Secret", WebhookSecret);
            // every test of the suite is the same client: the tests of the limiter have hosts of their own
            builder.UseSetting("RateLimit:PermitsPerMinute", "0");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedClock(new DateTimeOffset(Today.AddHours(12), TimeSpan.Zero)));
            });
            ConfigureBroker(builder);
        });

        await OnDatabaseAsync(db => db.Database.MigrateAsync());
        Client = _factory.CreateClient();
        await AfterStartAsync();
    }

    /// <summary>What a fixture starts next to the API, once the database has its schema.</summary>
    protected virtual Task AfterStartAsync() => Task.CompletedTask;

    /// <summary>No broker here and no worker: the events of the API stay in the outbox.</summary>
    protected virtual void ConfigureBroker(IWebHostBuilder builder) => builder.UseSetting("Messaging:Provider", "None");

    protected virtual Task StartBrokerAsync() => Task.CompletedTask;

    protected virtual ValueTask StopBrokerAsync() => ValueTask.CompletedTask;

    /// <summary>Runs something against the database with a context of its own, as another process would.</summary>
    public async Task<T> OnDatabaseAsync<T>(Func<AppDbContext, Task<T>> work)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public Task OnDatabaseAsync(Func<AppDbContext, Task> work) =>
        OnDatabaseAsync(async db => { await work(db); return true; });

    public IReadOnlyList<Type> HostedServices()
    {
        return Services.GetServices<IHostedService>().Select(s => s.GetType()).ToList();
    }

    /// <summary>Empties every table of the model.</summary>
    public async Task ResetAsync()
    {
        await OnDatabaseAsync(async db =>
        {
            var tables = db.Model.GetEntityTypes().Select(t => t.GetTableName()).Where(t => t is not null).Distinct();
            var list = string.Join(", ", tables.Select(t => '"' + t + '"'));
#pragma warning disable EF1002 // the names come from the model, not from a request
            await db.Database.ExecuteSqlRawAsync($"TRUNCATE TABLE {list} RESTART IDENTITY CASCADE");
#pragma warning restore EF1002
        });
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (_factory is not null) await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
        await _storage.DisposeAsync();
        await StopBrokerAsync();
        GC.SuppressFinalize(this);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "API with a real database";
}
