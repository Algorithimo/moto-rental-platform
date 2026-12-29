using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The published API and its database are in two regions, and each round trip between them costs about 14 ms: the time
/// of the creation of a rental is mostly the number of its trips (#192, NFR-16). The list is exact on purpose.
/// </summary>
[Collection(ApiCollection.Name)]
public class RentalCreationTripsTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly string[] Creation =
    [
        "SELECT Drivers, Motorcycles, Rentals",
        "INSERT Rentals",
    ];

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task The_creation_of_a_rental_makes_exactly_these_trips_to_the_database() =>
        AssertTrips(Creation, await TripsOfACreationAsync(key: null, atLeast: 0));

    [Fact]
    public async Task With_an_idempotency_key_it_makes_two_more_and_a_last_one_that_removes_expired_keys()
    {
        // the last one is the removal (LOCK, because of its FOR UPDATE): it comes after the answer, so no client waits
        string[] expected = ["INSERT IdempotencyKeys", .. Creation, "UPDATE IdempotencyKeys", "LOCK IdempotencyKeys"];

        AssertTrips(expected, await TripsOfACreationAsync(key: "counted", atLeast: expected.Length));
    }

    [Fact]
    public async Task Of_the_rentals_of_the_driver_and_of_the_motorcycle_only_the_active_ones_are_read()
    {
        var rented = await api.Client.RegisterMotorcycleAsync();
        var free = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D24", identifier: "MOTO-002");
        var driver = await api.Client.SignUpDriverAsync();
        var past = await api.Client.RentAsync(driver.Id, free.Id);
        await api.Client.PostAsync($"/api/rentals/{past.Id}/return", new { returnDate = "2030-06-18" });
        var active = await api.Client.RentAsync(driver.Id, rented.Id);

        Assert.Equal((active.Id, active.Id), await RentalsReadAsync(rented.Id));
        Assert.Equal((active.Id, null), await RentalsReadAsync(free.Id));

        Task<(Guid? Driver, Guid? Motorcycle)> RentalsReadAsync(Guid motorcycle) => api.OnDatabaseAsync(db =>
            new RentalRepository(db).WithPartiesAsync(driver.Id, motorcycle, (d, m) =>
                Task.FromResult((d!.Rentals.SingleOrDefault()?.Id, m!.Rentals.SingleOrDefault()?.Id))));
    }

    private async Task<IReadOnlyList<string>> TripsOfACreationAsync(string? key, int atLeast)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        var trips = new DatabaseTrips();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(trips.Interceptors))));
        using var client = host.CreateClient();
        if (key is not null) client.DefaultRequestHeaders.Add("Idempotency-Key", key);

        (await client.RentAsync(driver.Id, motorcycle.Id)).AssertCreated();

        var made = new List<string>();
        await Eventually.TrueAsync(() =>
        {
            made.AddRange(trips.Take());
            return Task.FromResult(made.Count >= atLeast);
        }, $"{atLeast} trips to the database");
        return made;
    }

    private static void AssertTrips(IReadOnlyList<string> expected, IReadOnlyList<string> made) => Assert.True(expected.SequenceEqual(made),
        $"""
        The creation of a rental went to the database {made.Count} times, and {expected.Count} were expected.
        Expected: {string.Join(" | ", expected)}
        Made:     {string.Join(" | ", made)}
        Fewer trips: change the list. One more: each costs about 14 ms at the published API (docs/milestone-1/192-rental-creation-time),
        so look first for a way to send it together with another; if it has to stay, change the list and say why in the pull request.
        """);
}
