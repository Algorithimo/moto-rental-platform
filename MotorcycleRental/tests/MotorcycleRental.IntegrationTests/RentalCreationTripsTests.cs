using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Infrastructure.Data;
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
        "SELECT Drivers, Rentals",
        "LOCK Motorcycles",
        "SELECT Motorcycles, Rentals",
        "SAVEPOINT",
        "INSERT Rentals",
        "RELEASE SAVEPOINT",
        "COMMIT",
    ];

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task The_creation_of_a_rental_makes_exactly_these_trips_to_the_database() =>
        AssertTrips(Creation, await TripsOfACreationAsync(key: null));

    [Fact]
    public async Task With_an_idempotency_key_it_makes_two_more_to_claim_the_key_and_to_keep_the_answer() =>
        AssertTrips(["INSERT IdempotencyKeys", .. Creation, "UPDATE IdempotencyKeys"], await TripsOfACreationAsync(key: "counted"));

    private async Task<IReadOnlyList<string>> TripsOfACreationAsync(string? key)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        var trips = new DatabaseTrips();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(trips.Interceptors))));
        using var client = host.CreateClient();
        if (key is not null) client.DefaultRequestHeaders.Add("Idempotency-Key", key);

        (await client.RentAsync(driver.Id, motorcycle.Id)).AssertCreated();

        return trips.Take();
    }

    private static void AssertTrips(IReadOnlyList<string> expected, IReadOnlyList<string> made) => Assert.True(expected.SequenceEqual(made),
        $"""
        The creation of a rental went to the database {made.Count} times, and {expected.Count} were expected.
        Expected: {string.Join(" | ", expected)}
        Made:     {string.Join(" | ", made)}
        Fewer trips: change the list. One more: each costs about 14 ms at the published API (docs/issues/192-rental-creation-time),
        so look first for a way to send it together with another; if it has to stay, change the list and say why in the pull request.
        """);
}
