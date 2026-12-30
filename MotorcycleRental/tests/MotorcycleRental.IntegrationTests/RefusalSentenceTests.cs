using System.Net;
using System.Net.Http.Json;
using System.Data.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A record changed by someone else while a request was saving it: the refusal says what changed and what to do
/// (#181). The order is forced on the real database, so it happens in every run. Since #188 an operation on a motorcycle
/// waits for the other one and then answers as in sequence. Cases that do not cause a conflict are held too.
/// </summary>
[Collection(ApiCollection.Name)]
public class RefusalSentenceTests(ApiFixture api) : IAsyncLifetime
{
    private const string DriverChanged = "The driver was changed or deleted by another request. Read it again and repeat the operation";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_photo_of_a_driver_removed_while_it_is_saved_is_told_that_the_driver_changed()
    {
        var driver = await api.Client.SignUpWithPhotoAsync();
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
        var driver = await api.Client.SignUpWithPhotoAsync();
        var rental = await api.Client.RentAsync(motorcycle.Id);
        var other = new AnotherRequestBeforeTheSave(() => ReturnAsync(rental.Id));

        var answer = await SendPhotoAsync(other, driver.Id);

        Assert.True(other.Played, "The other request was not played");
        Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
    }

    [Fact]
    public async Task A_photo_sent_while_another_photo_of_the_driver_is_saved_is_told_that_the_driver_changed()
    {
        var driver = await api.Client.SignUpWithPhotoAsync();
        var other = new AnotherRequestBeforeTheSave(async () => Assert.Equal(HttpStatusCode.OK, (await SendPhotoAsync(api.Client, driver.Id)).Status));

        var answer = await SendPhotoAsync(other, driver.Id);

        Assert.True(other.Played, "The other request was not played");
        answer.AssertRefused(DriverChanged);
    }

    /// <summary>The version of the driver does not reach the rentals.</summary>
    [Fact]
    public async Task A_return_saved_while_a_photo_of_the_driver_is_stored_is_accepted()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpWithPhotoAsync();
        var rental = await api.Client.RentAsync(motorcycle.Id);
        var other = new AnotherRequestBeforeTheSave(async () => Assert.Equal(HttpStatusCode.OK, (await SendPhotoAsync(api.Client, driver.Id)).Status));
        await using var host = HostWith(other);
        using var client = host.CreateClient();

        var returned = await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" });

        Assert.True(other.Played, "The other request was not played");
        Assert.True(returned.Status == HttpStatusCode.OK, returned.ToString());
    }

    [Fact]
    public async Task A_new_plate_for_a_motorcycle_that_is_being_deleted_waits_and_is_told_that_it_is_not_found()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        await using var delete = await HeldTransaction.StartAsync(api, db => db.Motorcycles.ExecuteDeleteAsync());

        var change = ChangePlateAsync(motorcycle.Id, "DEF4G56");
        await api.UntilWaitingForALockAsync();
        await delete.CommitAsync();

        (await change).AssertNotFound("Motorcycle not found");
    }

    [Fact]
    public async Task A_new_plate_saved_while_another_plate_of_a_rented_before_motorcycle_is_saved_is_accepted()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpWithPhotoAsync();
        var rental = await api.Client.RentAsync(motorcycle.Id);
        await ReturnAsync(rental.Id);
        await using var other = await HeldTransaction.StartAsync(api, async db =>
        {
            (await db.Motorcycles.Include(m => m.Rentals).SingleAsync()).UpdatePlate("DEF4G56");
            await db.SaveChangesAsync();
        });

        var change = ChangePlateAsync(motorcycle.Id, "GHI7J89");
        await api.UntilWaitingForALockAsync();
        await other.CommitAsync();

        var answer = await change;
        Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
        Assert.Equal("GHI7J89", await api.OnDatabaseAsync(async db => (await db.Motorcycles.AsNoTracking().SingleAsync()).Plate.Value));
    }

    private async Task<Answer> ChangePlateAsync(Guid motorcycleId, string plate) =>
        await Answer.FromAsync(await api.Client.PutAsJsonAsync($"/api/admin/motorcycles/{motorcycleId}/plate", new { plate },
            TestContext.Current.CancellationToken));

    [Fact]
    public async Task A_delete_of_a_motorcycle_that_another_request_is_deleting_waits_and_is_told_that_it_is_not_found()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        await using var other = await HeldTransaction.StartAsync(api, db => db.Motorcycles.ExecuteDeleteAsync());

        var delete = DeleteAsync(api.Client, motorcycle.Id);
        await api.UntilWaitingForALockAsync();
        await other.CommitAsync();

        (await delete).AssertNotFound("Motorcycle not found");
    }

    [Fact]
    public async Task A_delete_whose_answer_is_lost_is_told_that_the_motorcycle_is_not_found_and_it_is_gone()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var lost = new FirstCommitAnswerIsLost();
        await using var host = HostWith(lost);
        using var client = host.CreateClient();

        var answer = await DeleteAsync(client, motorcycle.Id);

        Assert.True(lost.Lost, "The failure was not injected");
        answer.AssertNotFound("Motorcycle not found");
        (await api.Client.ReadAsync($"/api/admin/motorcycles/{motorcycle.Id}")).AssertNotFound("Motorcycle not found");
    }

    [Fact]
    public async Task A_delete_whose_connection_drops_before_the_commit_is_done_by_the_retry()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var lost = new FirstDeleteAnswerIsLost();
        await using var host = HostWith(lost);
        using var client = host.CreateClient();

        var answer = await DeleteAsync(client, motorcycle.Id);

        Assert.True(lost.Lost, "The failure was not injected");
        Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
        (await api.Client.ReadAsync($"/api/admin/motorcycles/{motorcycle.Id}")).AssertNotFound("Motorcycle not found");
    }

    private static async Task<Answer> DeleteAsync(HttpClient client, Guid motorcycleId) =>
        await Answer.FromAsync(await client.DeleteAsync($"/api/admin/motorcycles/{motorcycleId}", TestContext.Current.CancellationToken));

    private async Task<Answer> SendPhotoAsync(IInterceptor other, Guid driverId)
    {
        await using var host = HostWith(other);
        using var client = host.CreateClient();
        return await SendPhotoAsync(client, driverId);
    }

    private static async Task<Answer> SendPhotoAsync(HttpClient client, Guid driverId)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(Photos.Png), "file", "cnh.png" } };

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

    /// <summary>
    /// Lets the first delete of a motorcycle run and then fails as a connection that dropped before the commit, so the
    /// database undoes it and the retry deletes.
    /// </summary>
    private sealed class FirstDeleteAnswerIsLost : DbCommandInterceptor
    {
        public bool Lost { get; private set; }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (!Lost && command.CommandText.Contains("DELETE FROM \"Motorcycles\"", StringComparison.Ordinal))
            {
                Lost = true;
                await result.DisposeAsync();
                throw new NpgsqlException("The connection was dropped", new TimeoutException("No answer in time"));
            }

            return result;
        }
    }
}
