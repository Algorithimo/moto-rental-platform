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
/// (#181). The other change is played between the read and the save, on the real database, so it happens in every run.
/// Two cases that do not cause a conflict are held too.
/// </summary>
[Collection(ApiCollection.Name)]
public class RefusalSentenceTests(ApiFixture api) : IAsyncLifetime
{
    private const string DriverChanged = "The driver was changed or deleted by another request. Read it again and repeat the operation";
    private const string MotorcycleChanged = "The motorcycle was changed or deleted by another request. Read it again and repeat the operation";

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
        var driver = await api.Client.SignUpDriverAsync();
        var rental = await api.Client.RentAsync(driver.Id, motorcycle.Id);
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

    private async Task DeleteAsync(Guid motorcycleId) => Assert.Equal(HttpStatusCode.OK,
        (await api.Client.DeleteAsync($"/api/admin/motorcycles/{motorcycleId}", TestContext.Current.CancellationToken)).StatusCode);

    [Fact]
    public async Task A_delete_of_a_motorcycle_that_another_request_deleted_first_is_told_that_the_motorcycle_changed()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var other = new AnotherRequestBeforeTheSave(() => DeleteAsync(motorcycle.Id));
        await using var host = HostWith(other);
        using var client = host.CreateClient();

        var answer = await Answer.FromAsync(await client.DeleteAsync($"/api/admin/motorcycles/{motorcycle.Id}", TestContext.Current.CancellationToken));

        Assert.True(other.Played, "The other request was not played");
        answer.AssertRefused(MotorcycleChanged);
    }

    [Fact]
    public async Task A_delete_whose_answer_is_lost_is_told_that_the_motorcycle_changed_and_the_motorcycle_is_gone()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var lost = new FirstDeleteAnswerIsLost();
        await using var host = HostWith(lost);
        using var client = host.CreateClient();

        var answer = await Answer.FromAsync(await client.DeleteAsync($"/api/admin/motorcycles/{motorcycle.Id}", TestContext.Current.CancellationToken));

        Assert.True(lost.Lost, "The failure was not injected");
        answer.AssertRefused(MotorcycleChanged);
        (await api.Client.ReadAsync($"/api/admin/motorcycles/{motorcycle.Id}")).AssertNotFound("Motorcycle not found");
    }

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

    /// <summary>
    /// Lets the first delete of a motorcycle be done by the database and then fails as a connection that dropped before
    /// the answer, so the retry finds nothing to delete.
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
                await result.DisposeAsync(); // the statement runs to its end, so it is committed
                throw new NpgsqlException("The connection was dropped", new TimeoutException("No answer in time"));
            }

            return result;
        }
    }
}
