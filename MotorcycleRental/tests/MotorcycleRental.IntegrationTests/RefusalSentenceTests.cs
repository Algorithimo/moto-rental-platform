using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A record changed by someone else while a request was saving it: the refusal says what changed and what to do
/// (#181). The other change is played between the read and the save, on the real database, so it happens in every run.
/// Two cases that do not cause a conflict are held too.
/// </summary>
[Collection(ApiCollection.Name)]
public class RefusalSentenceTests(ApiFixture api) : IAsyncLifetime
{
    private const string DriverChanged = "The driver was changed by another request. Read it again and repeat the operation";
    private const string MotorcycleChanged = "The motorcycle was changed by another request. Read it again and repeat the operation";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_photo_of_a_driver_removed_while_it_is_saved_is_told_that_the_driver_changed()
    {
        var driver = await api.Client.SignUpDriverAsync();
        // No endpoint removes a driver: the row is removed in the database, as a person with access to it would
        var other = new AnotherRequestBeforeTheSave(() => api.OnDatabaseAsync(db => db.Drivers.ExecuteDeleteAsync()));

        var answer = await SendPhotoAsync(other, driver.Id);

        Assert.True(other.Played, "The other request was not played");
        answer.AssertRefused(DriverChanged);
    }

    [Fact]
    public async Task A_photo_sent_while_a_rental_of_the_driver_is_returned_is_stored()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        var rental = await api.Client.RentAsync(driver.Id, motorcycle.Id);
        var other = new AnotherRequestBeforeTheSave(() => ReturnAsync(rental.Id));

        var answer = await SendPhotoAsync(other, driver.Id);

        Assert.True(other.Played, "The other request was not played");
        Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
    }

    [Fact]
    public async Task A_new_plate_for_a_motorcycle_deleted_while_it_is_saved_is_told_that_the_motorcycle_changed()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var other = new AnotherRequestBeforeTheSave(() => DeleteAsync(motorcycle.Id));

        var answer = await ChangePlateAsync(other, motorcycle.Id, "DEF4G56");

        Assert.True(other.Played, "The other request was not played");
        answer.AssertRefused(MotorcycleChanged);
    }

    [Fact]
    public async Task A_new_plate_saved_while_another_plate_of_a_rented_before_motorcycle_is_saved_is_accepted()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        var rental = await api.Client.RentAsync(driver.Id, motorcycle.Id);
        await ReturnAsync(rental.Id);
        var other = new AnotherRequestBeforeTheSave(async () => Assert.Equal(HttpStatusCode.OK,
            (await api.Client.PutAsJsonAsync($"/api/admin/motorcycles/{motorcycle.Id}/plate", new { plate = "DEF4G56" },
                TestContext.Current.CancellationToken)).StatusCode));

        var answer = await ChangePlateAsync(other, motorcycle.Id, "GHI7J89");

        Assert.True(other.Played, "The other request was not played");
        Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
    }

    private async Task<Answer> ChangePlateAsync(IInterceptor other, Guid motorcycleId, string plate)
    {
        await using var host = HostWith(other);
        using var client = host.CreateClient();

        return await Answer.FromAsync(await client.PutAsJsonAsync($"/api/admin/motorcycles/{motorcycleId}/plate", new { plate },
            TestContext.Current.CancellationToken));
    }

    private async Task DeleteAsync(Guid motorcycleId) => Assert.Equal(HttpStatusCode.OK,
        (await api.Client.DeleteAsync($"/api/admin/motorcycles/{motorcycleId}", TestContext.Current.CancellationToken)).StatusCode);

    private async Task<Answer> SendPhotoAsync(IInterceptor other, Guid driverId)
    {
        await using var host = HostWith(other);
        using var client = host.CreateClient();
        using var form = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "cnh.png" } };

        return await Answer.FromAsync(await client.PostAsync($"/api/drivers/{driverId}/cnh-image", form, TestContext.Current.CancellationToken));
    }

    private async Task ReturnAsync(Guid rentalId)
    {
        var returned = await api.Client.PostAsync($"/api/rentals/{rentalId}/return", new { returnDate = "2030-06-18" });
        Assert.True(returned.Status == HttpStatusCode.OK, returned.ToString());
    }

    private WebApplicationFactory<Program> HostWith(IInterceptor interceptor) =>
        api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(interceptor))));
}
