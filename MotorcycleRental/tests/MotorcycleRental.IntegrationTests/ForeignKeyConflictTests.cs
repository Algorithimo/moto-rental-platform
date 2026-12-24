using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A motorcycle deleted and rented at the same moment (#163). The other request is played between the checks of the
/// service and its save, so the foreign key refuses the save every time and no race has to be won.
/// </summary>
[Collection(ApiCollection.Name)]
public class ForeignKeyConflictTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_motorcycle_rented_while_it_is_deleted_is_kept_and_the_delete_is_refused_as_the_check_does()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        var other = new AnotherRequestBeforeTheSave(() => api.OnDatabaseAsync(async db =>
        {
            db.Rentals.Add(new Rental(motorcycle.Id, driver.Id, RentalPlan.Days7, ApiFixture.Today));
            await db.SaveChangesAsync();
        }));
        await using var host = HostWith(other);
        using var client = host.CreateClient();

        var response = await client.DeleteAsync($"/api/admin/motorcycles/{motorcycle.Id}", TestContext.Current.CancellationToken);
        var answer = new Answer(response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken));

        Assert.True(other.Played, "The other request was not played");
        Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
        Assert.Equal(["Motorcycle cannot be deleted because it has rental records"], answer.Errors);
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
    }

    [Theory]
    [InlineData("Motorcycles", "Motorcycle not found")]
    [InlineData("Drivers", "Driver not found")]
    public async Task A_rental_of_what_is_deleted_before_the_save_answers_404_as_the_check_does(string table, string message)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        var other = new AnotherRequestBeforeTheSave(() => api.OnDatabaseAsync(db =>
            table == "Motorcycles" ? db.Motorcycles.ExecuteDeleteAsync() : db.Drivers.ExecuteDeleteAsync()));
        await using var host = HostWith(other);
        using var client = host.CreateClient();

        var answer = await client.RentAsync(driver.Id, motorcycle.Id);

        Assert.True(other.Played, "The other request was not played");
        Assert.Equal(HttpStatusCode.NotFound, answer.Status);
        Assert.Equal([message], answer.Errors);
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
    }

    private WebApplicationFactory<Program> HostWith(AnotherRequestBeforeTheSave other) =>
        api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(other))));

    /// <summary>Does the work of another request, with a connection of its own, just before the first save of the host.</summary>
    private sealed class AnotherRequestBeforeTheSave(Func<Task> work) : SaveChangesInterceptor
    {
        public bool Played { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Played)
            {
                Played = true;
                await work();
            }

            return result;
        }
    }
}
