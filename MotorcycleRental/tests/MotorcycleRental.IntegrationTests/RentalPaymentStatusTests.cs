using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The rental tells how its payment is, wherever it is read (D255). The driver of each rental is person 1.</summary>
[Collection(ApiCollection.Name)]
public class RentalPaymentStatusTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly DateTime Now = DateTimeOffset.FromUnixTimeSeconds(SignedEvents.Now).UtcDateTime;

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>The field as it is written; it is there also when it is null.</summary>
    private static string? StatusIn(JsonElement rental) => rental.GetProperty("paymentStatus").GetString();

    /// <summary>What the rental and the list of its driver say to who asks, which must be the same.</summary>
    private static async Task<string?> StatusReadByAsync(HttpClient client, Guid rental)
    {
        var read = await client.ReadAsync($"/api/rentals/{rental}");
        Assert.Equal(HttpStatusCode.OK, read.Status);
        var list = await client.ReadAsync($"/api/rentals/driver/{read.Data.GetProperty("driverId").GetGuid()}");
        var listed = Assert.Single(list.Data.GetProperty("items").EnumerateArray(), r => r.GetProperty("id").GetGuid() == rental);
        Assert.Equal(StatusIn(read.Data), StatusIn(listed));
        return StatusIn(read.Data);
    }

    [Fact]
    public async Task A_returned_rental_is_waiting_in_the_answer_of_the_return_in_the_rental_and_in_the_list()
    {
        var rental = await api.RentForSevenDaysAsync();

        var returned = await api.Client.PostAsync($"/api/rentals/{rental}/return", new { returnDate = "2030-06-18" });

        Assert.Equal((HttpStatusCode.OK, "Waiting"), (returned.Status, StatusIn(returned.Data)));
        Assert.Equal("Waiting", await StatusReadByAsync(api.DriverNumber(1), rental));
    }

    [Fact]
    public async Task A_rental_paid_or_refused_says_so_to_its_driver_and_to_the_administrator()
    {
        var rentals = await api.StoreChargesAsync(Now, Now, Now);
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendEventAsync(SignedEvents.Paid(rentals[0]))).Status);
        await api.OnDatabaseAsync(db => new PaymentRepository(db).RecordRefusedAsync(new ClaimedCharge(rentals[1], 21000, 1, Now), "answered 422"));

        foreach (var who in new[] { api.DriverNumber(1), api.Person(3, roles: "admin") })
        {
            Assert.Equal("Paid", await StatusReadByAsync(who, rentals[0]));
            Assert.Equal("Refused", await StatusReadByAsync(who, rentals[1]));
            Assert.Equal("Waiting", await StatusReadByAsync(who, rentals[2]));
        }

        (await api.DriverNumber(2).ReadAsync($"/api/rentals/{rentals[0]}")).AssertNotFound("Rental not found");
    }

    [Fact]
    public async Task A_rental_with_no_payment_says_nothing_of_it()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        await api.Client.SignUpWithPhotoAsync();
        var created = await api.Client.RentAsync(motorcycle.Id);
        created.AssertCreated();
        Assert.Null(StatusIn(created.Data));
        Assert.Null(await StatusReadByAsync(api.Client, created.Id));

        // As one returned before the platform charged
        Assert.Equal(HttpStatusCode.OK, (await api.Client.PostAsync($"/api/rentals/{created.Id}/return", new { returnDate = "2030-06-18" })).Status);
        await api.OnDatabaseAsync(db => db.Payments.ExecuteDeleteAsync(TestContext.Current.CancellationToken));
        Assert.Null(await StatusReadByAsync(api.Client, created.Id));
    }
}
