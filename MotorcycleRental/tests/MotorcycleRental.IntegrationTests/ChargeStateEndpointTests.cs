using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What the API tells about the charges, with no worker running.</summary>
[Collection(ApiCollection.Name)]
public class ChargeStateEndpointTests(ApiFixture api) : IAsyncLifetime
{
    private const string Address = "/health/charges";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static async Task<(HttpStatusCode Status, string Body)> GetAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Address, TestContext.Current.CancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_administrator_sees_how_many_wait_the_oldest_and_the_attempts_and_nothing_of_a_rental()
    {
        Assert.Equal((HttpStatusCode.OK, """{"waiting":0,"oldestAgeSeconds":0,"mostAttempts":0,"refused":0,"unconfirmed":0,"oldestUnconfirmedAgeSeconds":0}"""), await GetAsync(api.Client));

        // One tried five times and never accepted, one accepted and then failing, one refused
        var due = DateTime.UtcNow;
        var rentals = await api.StoreChargesAsync(due, due, due);
        // accepted 30 s after it was stored: the two ages are not the same number
        var accepted = (await api.PaymentOfAsync(rentals[1])).CreatedAt.AddSeconds(30);
        await api.OnDatabaseAsync(async db =>
        {
            var payments = new PaymentRepository(db);
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                foreach (var claim in await payments.ClaimDueAsync(due, due, 10))
                {
                    if (claim.RentalId == rentals[1] && attempt == 1) await payments.RecordAcceptedAsync(claim, accepted, due);
                    if (claim.RentalId == rentals[2]) await payments.RecordRefusedAsync(claim, "answered 422");
                }
            }
            return true;
        });
        var stored = (await api.PaymentOfAsync(rentals[0])).CreatedAt;
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new MovableClock(stored.AddSeconds(95.9)));
        }));
        using var client = host.CreateClient();

        Assert.Equal((HttpStatusCode.OK, """{"waiting":1,"oldestAgeSeconds":95,"mostAttempts":5,"refused":1,"unconfirmed":1,"oldestUnconfirmedAgeSeconds":65}"""), await GetAsync(client));
    }

    [Fact]
    public async Task An_accepted_charge_stops_being_counted_when_it_is_paid_or_refused()
    {
        var due = DateTime.UtcNow;
        var rentals = await api.StoreChargesAsync(due, due);
        await api.OnDatabaseAsync(async db =>
        {
            var payments = new PaymentRepository(db);
            foreach (var claim in await payments.ClaimDueAsync(due, due, 10))
            {
                await payments.RecordAcceptedAsync(claim, due, due);
                if (claim.RentalId == rentals[0]) await payments.ConfirmAsync(claim.RentalId, claim.AmountInCents, "evt_43", due);
                else await payments.RecordRefusedAsync(claim, "answered 422");
            }
            return true;
        });

        Assert.Equal((HttpStatusCode.OK, """{"waiting":0,"oldestAgeSeconds":0,"mostAttempts":0,"refused":1,"unconfirmed":0,"oldestUnconfirmedAgeSeconds":0}"""), await GetAsync(api.Client));
    }

    [Fact]
    public async Task A_charge_accepted_again_keeps_the_age_of_the_first_time()
    {
        var due = DateTime.UtcNow;
        var rental = (await api.StoreChargesAsync(due))[0];
        var first = (await api.PaymentOfAsync(rental)).CreatedAt;
        await api.OnDatabaseAsync(async db =>
        {
            var payments = new PaymentRepository(db);
            foreach (var accepted in new[] { first, first.AddHours(1) })
            {
                foreach (var claim in await payments.ClaimDueAsync(due, due, 10))
                {
                    await payments.RecordAcceptedAsync(claim, accepted, due);
                }
            }
            return true;
        });
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new MovableClock(first.AddHours(2)));
        }));
        using var client = host.CreateClient();

        Assert.Equal((HttpStatusCode.OK, """{"waiting":0,"oldestAgeSeconds":0,"mostAttempts":0,"refused":0,"unconfirmed":1,"oldestUnconfirmedAgeSeconds":7200}"""), await GetAsync(client));
    }

    [Fact]
    public async Task With_the_database_down_it_answers_503()
    {
        // A port where nothing listens. The short timeout keeps the test fast.
        await using var host = api.NewHost(b =>
            b.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2"));
        using var client = host.CreateClient();

        Assert.Equal((HttpStatusCode.ServiceUnavailable, "Unhealthy"), await GetAsync(client));
    }
}
