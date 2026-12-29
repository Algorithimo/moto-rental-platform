using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What the API tells about the delay of the outbox, with no worker running.</summary>
[Collection(ApiCollection.Name)]
public class OutboxStateEndpointTests(ApiFixture api) : IAsyncLifetime
{
    private const string Address = "/health/outbox";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static async Task<(int Waiting, long OldestAgeSeconds, int OldestAttempts)> ReadAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Address, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(response.Headers.GetValues("Server-Timing"));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        // nothing else: no payload, no id, no error text of an event
        Assert.Equal(["waiting", "oldestAgeSeconds", "oldestAttempts"], body.EnumerateObject().Select(p => p.Name));
        return (body.GetProperty("waiting").GetInt32(), body.GetProperty("oldestAgeSeconds").GetInt64(), body.GetProperty("oldestAttempts").GetInt32());
    }

    private static async Task<HttpStatusCode> ReadyAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    [Fact]
    public async Task With_no_waiting_event_the_count_and_the_age_are_zero()
    {
        Assert.Equal((0, 0L, 0), await ReadAsync(api.Client));
        Assert.Equal(HttpStatusCode.OK, await ReadyAsync(api.Client));
    }

    [Fact]
    public async Task With_no_worker_the_age_of_a_registration_grows_the_attempts_stay_zero_and_the_API_stays_ready()
    {
        (await api.Client.RegisterMotorcycleAsync(year: 2024)).AssertCreated();
        var occurredAt = await api.OnDatabaseAsync(db => db.OutboxMessages.Select(m => m.OccurredAt).SingleAsync());
        // the clock of the API is one the test moves: the event is written with the time of the system
        var clock = new MovableClock(occurredAt.AddSeconds(5.9));
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
        }));
        using var client = host.CreateClient();

        Assert.Equal((1, 5L, 0), await ReadAsync(client));
        clock.UtcNow = occurredAt.AddDays(1).AddSeconds(0.9);
        Assert.Equal((1, 86_400L, 0), await ReadAsync(client));
        Assert.Equal(HttpStatusCode.OK, await ReadyAsync(client));
    }

    private static async Task<(HttpStatusCode Status, string Body)> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_removal_of_sent_events_changes_no_number()
    {
        var occurredAt = new DateTime(2030, 6, 10, 12, 0, 0, DateTimeKind.Utc);
        await api.OnDatabaseAsync(async db =>
        {
            var sent = new OutboxMessage(Guid.NewGuid(), "Test", "{}", occurredAt.AddDays(-40));
            sent.MarkAsSent(occurredAt.AddDays(-30));
            var waiting = new OutboxMessage(Guid.NewGuid(), "Test", "{}", occurredAt);
            waiting.MarkAsFailed("Something: went wrong");
            db.OutboxMessages.AddRange(sent, waiting);
            await db.SaveChangesAsync();
        });
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new MovableClock(occurredAt.AddSeconds(5)));
        }));
        using var client = host.CreateClient();
        var before = await ReadAsync(client);

        await using var scope = api.OnHost(services => services.CreateAsyncScope());
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Outbox
            .RemoveSentAsync(occurredAt, 500, TestContext.Current.CancellationToken));

        Assert.Equal((1, 5L, 1), before);
        Assert.Equal(before, await ReadAsync(client));
    }

    [Fact]
    public async Task It_is_not_in_the_Swagger_document()
    {
        await using var host = api.NewHost(b => b.UseSetting("Swagger:Enabled", "true"));
        using var client = host.CreateClient();

        var (status, document) = await GetAsync(client, "/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.DoesNotContain("/health", document);
    }

    [Fact]
    public async Task With_a_database_that_does_not_answer_it_answers_503_as_the_readiness_does()
    {
        // A port where nothing listens. The short timeout keeps the test fast.
        await using var host = api.NewHost(b =>
            b.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2"));
        using var client = host.CreateClient();

        var ready = await GetAsync(client, "/health/ready");

        Assert.Equal((HttpStatusCode.ServiceUnavailable, "Unhealthy"), ready);
        Assert.Equal(ready, await GetAsync(client, Address));
    }
}
