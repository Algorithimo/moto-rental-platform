using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A motorcycle deleted and rented at the same moment (#163). The other request has written and not committed when this
/// one arrives, and commits when this one is seen waiting, so the two meet in every run. The rental and the delete of
/// the other request are written straight to the database: these cases hold for code that takes no lock of ours too.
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
        await using var rental = await HeldTransaction.OfARentalAsync(api, driver.Id, motorcycle.Id);

        var delete = api.Client.DeleteAsync($"/api/admin/motorcycles/{motorcycle.Id}", TestContext.Current.CancellationToken);
        await api.UntilWaitingForALockAsync();
        await rental.CommitAsync();
        var answer = await Answer.FromAsync(await delete);

        answer.AssertRefused("Motorcycle cannot be deleted because it has rental records");
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
    }

    [Theory]
    [InlineData("Motorcycles", "Motorcycle not found")]
    [InlineData("Drivers", "Driver not found")]
    public async Task A_rental_of_what_is_deleted_while_it_is_saved_answers_404_as_the_check_does(string table, string message)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        await using var delete = await HeldTransaction.StartAsync(api, db =>
            table == "Motorcycles" ? db.Motorcycles.ExecuteDeleteAsync() : db.Drivers.ExecuteDeleteAsync());

        var rental = api.Client.RentAsync(driver.Id, motorcycle.Id);
        await api.UntilWaitingForALockAsync();
        await delete.CommitAsync();
        var answer = await rental;

        answer.AssertNotFound(message);
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
    }
}
