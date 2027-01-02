using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Api.LiveUpdates;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// What the open screens are told (#69). The changes are made in the host of the suite and the screens are connected to
/// another, so each of these is also the case of two instances. That something was not told is proved by a later notice.
/// </summary>
[Collection(ApiCollection.Name)]
public class LiveUpdatesTests(ApiFixture api) : IAsyncLifetime
{
    private const string Paid = "Paid", Refused = "Refused";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private WebApplicationFactory<Program> NewHost(Action<IWebHostBuilder>? configure = null) => api.NewHost(b =>
    {
        b.UseSetting("LiveUpdates:PollingIntervalSeconds", "0.1");
        configure?.Invoke(b);
    }).OnTheWebServer();

    private Task<LiveScreen> DriverAsync(WebApplicationFactory<Program> host, int number = 1, bool reads = true) =>
        LiveScreen.OpenAsync(host, LiveScreen.Driver, api.Issuer.Token(["driver"], subject: TestIssuer.Person(number)), reads: reads);

    private Task<LiveScreen> AdministratorAsync(WebApplicationFactory<Program> host) =>
        LiveScreen.OpenAsync(host, LiveScreen.Administrator, api.Issuer.Token(["admin"], subject: TestIssuer.Person(9)));

    private static string OfPayment(Guid rental, string status) => $$"""paymentChanged {"rentalId":"{{rental}}","status":"{{status}}"}""";

    private static string OfMotorcycle(Guid motorcycle, bool available) =>
        $$"""availabilityChanged {"motorcycleId":"{{motorcycle}}","available":{{(available ? "true" : "false")}}}""";

    private static string OfNotification(Guid notification) => $$"""notificationAdded {"notificationId":"{{notification}}"}""";

    /// <summary>A change with no fact behind it, for what matters only by arriving.</summary>
    private async Task<Guid> StoreAsync(LiveChangeKind kind = LiveChangeKind.Availability)
    {
        var record = Guid.NewGuid();
        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlAsync($"""
            INSERT INTO "LiveChanges" ("Id", "Kind", "RecordId", "Available", "CreatedAt")
            VALUES (gen_random_uuid(), {kind.ToString()}, {record}, {(kind == LiveChangeKind.Availability ? true : null)}, clock_timestamp())
            """, TestContext.Current.CancellationToken));
        return record;
    }

    [Fact]
    public async Task The_confirmation_of_a_payment_reaches_its_driver_in_every_open_page_and_nobody_else()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));
        await using var host = NewHost();
        await using var hers = await DriverAsync(host);
        await using var anotherPage = await DriverAsync(host);
        await using var another = await DriverAsync(host, number: 3);
        await using var administrator = await AdministratorAsync(host);

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendEventAsync(SignedEvents.Paid(rental))).Status);
        await hers.UntilToldAsync(OfPayment(rental, Paid));
        await anotherPage.UntilToldAsync(OfPayment(rental, Paid));

        var (motorcycle, notification) = (OfMotorcycle(await StoreAsync(), true), OfNotification(await StoreAsync(LiveChangeKind.Notification)));
        await another.UntilToldAsync(motorcycle);
        await administrator.UntilToldAsync(notification);
        await hers.UntilToldAsync(motorcycle);
        Assert.Equal([motorcycle], another.Told);
        Assert.Equal([notification], administrator.Told);
        Assert.Equal([OfPayment(rental, Paid), motorcycle], hers.Told);
    }

    [Fact]
    public async Task A_charge_refused_for_good_reaches_its_driver()
    {
        var rental = Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));
        await using var host = NewHost();
        await using var screen = await DriverAsync(host);

        await api.OnDatabaseAsync(async db =>
        {
            var payments = new PaymentRepository(db);
            var now = DateTime.UtcNow;
            var claim = Assert.Single(await payments.ClaimDueAsync(now.AddMinutes(1), now.AddMinutes(2), 10, TestContext.Current.CancellationToken));
            await payments.RecordRefusedAsync(claim, "answered 422");
        });

        await screen.UntilToldAsync(OfPayment(rental, Refused));
    }

    [Fact]
    public async Task A_motorcycle_rented_and_returned_is_told_to_every_driver_without_who_rented_it()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        await api.Client.SignUpWithPhotoAsync();
        await using var host = NewHost();
        await using var hers = await DriverAsync(host);
        await using var another = await DriverAsync(host, number: 3);

        var rental = await api.Client.RentAsync(motorcycle.Id);
        rental.AssertCreated();
        await hers.UntilToldAsync(OfMotorcycle(motorcycle.Id, false));
        await another.UntilToldAsync(OfMotorcycle(motorcycle.Id, false));

        Assert.Equal(HttpStatusCode.OK, (await api.Client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" })).Status);
        await hers.UntilToldAsync(OfMotorcycle(motorcycle.Id, true));
        await another.UntilToldAsync(OfMotorcycle(motorcycle.Id, true));
        Assert.Equal([OfMotorcycle(motorcycle.Id, false), OfMotorcycle(motorcycle.Id, true)], another.Told);
        Assert.Equal(another.Told, hers.Told);
    }

    /// <summary>One statement stores them all, the newest first, so one round reads them all: a page that took them in another order would keep the wrong state.</summary>
    [Fact]
    public async Task The_changes_of_one_motorcycle_in_the_same_round_are_told_in_the_order_they_happened()
    {
        var motorcycle = Guid.NewGuid();
        await using var host = NewHost();
        await using var screen = await DriverAsync(host);

        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlAsync($"""
            INSERT INTO "LiveChanges" ("Id", "Kind", "RecordId", "Available", "CreatedAt")
            SELECT gen_random_uuid(), 'Availability', {motorcycle}, n % 2 = 0, now() + n * interval '1 millisecond' FROM generate_series(100, 1, -1) n
            """, TestContext.Current.CancellationToken));
        var last = OfMotorcycle(await StoreAsync(), true);

        await screen.UntilToldAsync(last);
        Assert.Equal([.. Enumerable.Range(1, 100).Select(n => OfMotorcycle(motorcycle, n % 2 == 0))], screen.Told.Where(told => told != last));
    }

    [Fact]
    public async Task Each_of_two_instances_tells_its_own_screens_once()
    {
        await using var first = NewHost();
        await using var second = NewHost();
        await using var hers = await DriverAsync(first);
        await using var another = await DriverAsync(second, number: 3);

        string[] told = [OfMotorcycle(await StoreAsync(), true), OfMotorcycle(await StoreAsync(), true)];

        foreach (var screen in new[] { hers, another })
        {
            await screen.UntilToldAsync(told[1]);
            Assert.Equal(told, screen.Told);
        }
    }

    /// <summary>
    /// Silent: accepted and never answered, so only the limit of a round ends it. Npgsql asks the database to cancel and waits
    /// for that a while longer, and the API goes on answering what does not need the database.
    /// </summary>
    [Theory]
    [InlineData("Closed")]
    [InlineData("Silent")]
    public async Task With_the_database_out_nothing_is_told_and_what_happened_meanwhile_is_told_when_it_is_back(string outage)
    {
        var log = new RecordedLog();
        var database = new NpgsqlConnectionStringBuilder(api.ConnectionString);
        using var door = new DatabaseDoor(database.Host!, database.Port);
        (database.Host, database.Port, database.Timeout) = ("127.0.0.1", door.Port, 2);
        await using var host = NewHost(b => b
            .UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString)
            .UseSetting("LiveUpdates:RoundTimeoutSeconds", "0.5")
            .ConfigureTestServices(services => services.RemoveAll<ILoggerFactory>().AddSingleton<ILoggerFactory>(log)));
        await using var screen = await DriverAsync(host);
        var before = OfMotorcycle(await StoreAsync(), true);
        await screen.UntilToldAsync(before);
        RecordedLog.Entry[] Failed() => [.. log.Entries.Where(e => e.Text.Contains("could not be read", StringComparison.Ordinal))];

        door.Shut(Enum.Parse<Outage>(outage));
        var meanwhile = OfMotorcycle(await StoreAsync(), true);
        await Eventually.TrueAsync(() => Task.FromResult(Failed().Length >= 3), "three rounds that failed", timeoutSeconds: 40);
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal([before], screen.Told);

        door.Open();
        await screen.UntilToldAsync(meanwhile);

        Assert.Equal([before, meanwhile], screen.Told);
        Assert.All(Failed(), e => Assert.Equal(LogLevel.Warning, e.Level));
        Assert.DoesNotContain(log.Entries, e => e.Level >= LogLevel.Error && e.Category.StartsWith("MotorcycleRental", StringComparison.Ordinal));
    }

    /// <summary>Enough changes at once to fill what the network keeps for a client that does not read.</summary>
    [Fact]
    public async Task A_client_that_stops_reading_holds_nobody_and_loses_its_connection()
    {
        await using var host = NewHost();
        await using var reads = await DriverAsync(host);
        await using var stopped = await DriverAsync(host, number: 3, reads: false);
        var connections = host.Services.GetRequiredService<LiveConnections>();
        const int many = 60_000;

        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlAsync($"""
            INSERT INTO "LiveChanges" ("Id", "Kind", "RecordId", "Available", "CreatedAt")
            SELECT gen_random_uuid(), 'Availability', gen_random_uuid(), true, clock_timestamp() FROM generate_series(1, {many})
            """, TestContext.Current.CancellationToken));
        await Eventually.TrueAsync(() => Task.FromResult(reads.Told.Count >= many), "all of them told to the one that reads");
        var later = await StoreAsync();
        await reads.UntilToldAsync(OfMotorcycle(later, true));

        Assert.Equal(2, connections.Count);
        await Eventually.TrueAsync(() => Task.FromResult(connections.Count == 1), "the one that stopped loses its connection", timeoutSeconds: 40);
        await reads.UntilToldAsync(OfMotorcycle(await StoreAsync(), true));
    }

    [Fact]
    public async Task With_nobody_connected_the_database_is_not_asked_and_the_first_round_after_it_removes_the_old_changes()
    {
        var trips = new DatabaseTrips();
        await using var host = NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(trips.Interceptors))));
        using (host.CreateClient()) { } // starts it
        var old = await StoreAsync();
        await api.OnDatabaseAsync(db => db.LiveChanges.Where(c => c.RecordId == old)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.CreatedAt, DateTime.UtcNow.AddHours(-2)), TestContext.Current.CancellationToken));
        var recent = await StoreAsync();
        // ten rounds of this host
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        Assert.Empty(trips.Take());

        await using (var screen = await DriverAsync(host))
        {
            await screen.UntilToldAsync(OfMotorcycle(recent, true));
            await Eventually.TrueAsync(() => api.OnDatabaseAsync(async db => !await db.LiveChanges.AnyAsync(c => c.RecordId == old)), "the old change is removed");
            Assert.Equal([OfMotorcycle(recent, true)], screen.Told);
        }

        await Eventually.TrueAsync(() => Task.FromResult(host.Services.GetRequiredService<LiveConnections>().Count == 0), "nobody is connected");
        // the round that was running ends
        await Task.Delay(500, TestContext.Current.CancellationToken);
        trips.Take();
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        Assert.Empty(trips.Take());
    }

    [Fact]
    public async Task Turned_off_the_addresses_do_not_exist()
    {
        await using var host = api.NewHost(b => b.UseSetting("LiveUpdates:Enabled", "false"));
        using var client = host.CreateClient();
        using var nobody = host.CreateClient().SignIn(null);

        foreach (var address in new[] { LiveScreen.Driver, LiveScreen.Administrator })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.ReadAsync(address)).Status);
            Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.ReadAsync(address)).Status);
        }
    }

    [Fact]
    public async Task The_API_stops_with_screens_open_and_closes_them()
    {
        var host = NewHost();
        await using var screen = await DriverAsync(host);

        var time = Stopwatch.StartNew();
        await host.DisposeAsync();

        Assert.InRange(time.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(15));
        await screen.Ended.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }
}

/// <summary>The one change that the worker makes, through the real broker.</summary>
[Collection(ApiWithBrokerCollection.Name)]
public class LiveNotificationTests(ApiWithBrokerFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.StartCleanAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_notification_that_the_worker_stores_reaches_the_administrator_and_no_driver()
    {
        await using var host = api.NewHost(b => b.UseSetting("LiveUpdates:PollingIntervalSeconds", "0.1")).OnTheWebServer();
        await using var administrator = await LiveScreen.OpenAsync(host, LiveScreen.Administrator, api.Issuer.Token(["admin"]));
        await using var driver = await LiveScreen.OpenAsync(host, LiveScreen.Driver, api.Issuer.Token(["driver"]));

        var motorcycle = await api.Client.RegisterMotorcycleAsync(year: 2024);
        await Eventually.TrueAsync(() => Task.FromResult(administrator.Told.Count > 0), "the administrator is told");

        var notification = Assert.Single((await api.Client.ReadAsync("/api/admin/notifications")).Data.GetProperty("items").EnumerateArray());
        Assert.Equal($$"""notificationAdded {"notificationId":"{{notification.GetProperty("id").GetGuid()}}"}""", Assert.Single(administrator.Told));

        await api.Client.SignUpWithPhotoAsync();
        (await api.Client.RentAsync(motorcycle.Id)).AssertCreated();
        await Eventually.TrueAsync(() => Task.FromResult(driver.Told.Count > 0), "the driver is told of the rental");
        Assert.StartsWith("availabilityChanged", Assert.Single(driver.Told));
    }
}
