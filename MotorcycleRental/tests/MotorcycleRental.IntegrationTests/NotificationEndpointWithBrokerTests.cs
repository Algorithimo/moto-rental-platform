using System.Net;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// Step 2 of the happy path seen by an administrator: a motorcycle of the cutoff year is registered through the API,
/// travels through the real broker to the worker, and its notification is read back from the endpoint.
/// </summary>
[Collection(ApiWithBrokerCollection.Name)]
public class NotificationEndpointWithBrokerTests(ApiWithBrokerFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await api.ResetAsync();
        await api.ConsumerIsListeningAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_motorcycle_of_the_cutoff_year_registered_through_the_api_is_listed_as_a_notification()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-2024", year: 2024);

        Answer listed = null!;
        await Eventually.TrueAsync(async () =>
        {
            listed = await api.Client.ReadAsync("/api/admin/notifications");
            return listed.Data.GetProperty("total").GetInt32() >= 1;
        }, "the notification of the motorcycle of 2024 listed by the endpoint");

        Assert.Equal(HttpStatusCode.OK, listed.Status);
        Assert.Equal(1, listed.Data.GetProperty("total").GetInt32());
        var item = Assert.Single(listed.Data.GetProperty("items").EnumerateArray());
        Assert.Equal(motorcycle.Id, item.GetProperty("motorcycleId").GetGuid());
        Assert.Equal(2024, item.GetProperty("year").GetInt32());
        Assert.Equal("MOTO-2024", item.GetProperty("identifier").GetString());
        Assert.Equal("Model A", item.GetProperty("model").GetString());
        Assert.Equal("ABC1D23", item.GetProperty("plate").GetString());
    }
}
