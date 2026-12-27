using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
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
/// The plate of a motorcycle does not change while it is rented (BR-05), also when the change of plate and the rental
/// meet (#188). The change of plate and the delete lock the row of the motorcycle before reading it; a rental takes no
/// lock of ours, and its foreign key waits for them and makes them wait (ADR 0011, changed by #192). The order in which
/// they meet is forced, so it happens in every run.
/// </summary>
[Collection(ApiCollection.Name)]
public class PlateChangeRaceTests(ApiFixture api) : IAsyncLifetime
{
    private const string Rented = "Cannot update plate while motorcycle has active rentals";
    private const string MotorcycleChanged = "The motorcycle was changed or deleted by another request. Read it again and repeat the operation";
    private const string OldPlate = "ABC1D23";
    private const string NewPlate = "DEF4G56";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_plate_changed_while_a_rental_is_being_stored_is_refused_as_in_sequence_and_the_old_plate_stays()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        var driver = await api.Client.SignUpDriverAsync();
        await using var rental = await HeldTransaction.OfARentalAsync(api, driver.Id, motorcycle.Id);

        var change = ChangePlateAsync(api.Client, motorcycle.Id, NewPlate);
        await api.UntilWaitingForALockAsync();
        await rental.CommitAsync();

        (await change).AssertRefused(Rented);
        Assert.Equal(OldPlate, await StoredPlateAsync());
        Assert.Equal(1, await ActiveRentalsAsync());
    }

    [Fact]
    public async Task A_change_of_plate_that_arrives_while_the_API_stores_a_rental_waits_and_is_refused()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        var driver = await api.Client.SignUpDriverAsync();
        await using var rentals = await StoppedRentals.StartAsync(api);

        var rental = api.Client.RentAsync(driver.Id, motorcycle.Id);
        await api.UntilWaitingForALockAsync();
        var change = ChangePlateAsync(api.Client, motorcycle.Id, NewPlate);
        await api.UntilWaitingForALockAsync(sessions: 2);
        await rentals.LetThemCommitAsync();

        (await rental).AssertCreated();
        (await change).AssertRefused(Rented);
        Assert.Equal(OldPlate, await StoredPlateAsync());
        Assert.Equal(1, await ActiveRentalsAsync());
    }

    [Fact]
    public async Task A_change_of_plate_that_arrives_after_a_rental_read_the_motorcycle_and_before_it_is_stored_comes_first_and_both_are_done()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        var driver = await api.Client.SignUpDriverAsync();
        Answer? change = null;
        await using var host = HostWith(new AnotherRequestBeforeTheSave(async () =>
        {
            change = await ChangePlateAsync(api.Client, motorcycle.Id, NewPlate);
            Assert.Equal(0, await ActiveRentalsAsync());
        }));
        using var client = host.CreateClient();

        var rental = await client.RentAsync(driver.Id, motorcycle.Id);

        AssertChanged(change!);
        rental.AssertCreated();
        Assert.Equal(NewPlate, await StoredPlateAsync());
        Assert.Equal(1, await ActiveRentalsAsync());
    }

    [Fact]
    public async Task A_rental_asked_while_the_plate_is_being_changed_waits_and_both_are_done()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        var driver = await api.Client.SignUpDriverAsync();
        Task<Answer>? rental = null;
        await using var host = HostWith(new AnotherRequestBeforeTheSave(async () =>
        {
            rental = api.Client.RentAsync(driver.Id, motorcycle.Id);
            await api.UntilWaitingForALockAsync();
        }));
        using var client = host.CreateClient();

        var change = await ChangePlateAsync(client, motorcycle.Id, NewPlate);

        AssertChanged(change);
        (await rental!).AssertCreated();
        Assert.Equal(NewPlate, await StoredPlateAsync());
        Assert.Equal(1, await ActiveRentalsAsync());
    }

    [Fact]
    public async Task In_sequence_the_plate_changes_before_and_after_a_rental_and_not_during_it()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        var driver = await api.Client.SignUpDriverAsync();

        AssertChanged(await ChangePlateAsync(api.Client, motorcycle.Id, NewPlate));
        var rental = await api.Client.RentAsync(driver.Id, motorcycle.Id);
        rental.AssertCreated();
        (await ChangePlateAsync(api.Client, motorcycle.Id, OldPlate)).AssertRefused(Rented);
        Assert.Equal(NewPlate, await StoredPlateAsync());
        await api.Client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" });
        AssertChanged(await ChangePlateAsync(api.Client, motorcycle.Id, OldPlate));
        await api.AssertNothingLeftOpenAsync();
    }

    [Fact]
    public async Task A_change_of_plate_does_not_wait_for_ever_for_a_motorcycle_that_another_request_keeps()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        await using (await HeldTransaction.StartAsync(api, KeepTheMotorcyclesAsync))
        {
            (await ChangePlateAsync(api.Client, motorcycle.Id, NewPlate)).AssertRefused(MotorcycleChanged);
        }

        Assert.Equal(OldPlate, await StoredPlateAsync());
        AssertChanged(await ChangePlateAsync(api.Client, motorcycle.Id, NewPlate));
    }

    [Fact]
    public async Task A_rental_does_not_wait_for_ever_for_a_motorcycle_that_another_request_keeps()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        var driver = await api.Client.SignUpDriverAsync();
        await using (await HeldTransaction.StartAsync(api, KeepTheMotorcyclesAsync))
        {
            (await api.Client.RentAsync(driver.Id, motorcycle.Id)).AssertRefused(MotorcycleChanged);
        }

        Assert.Equal(0, await ActiveRentalsAsync());
        (await api.Client.RentAsync(driver.Id, motorcycle.Id)).AssertCreated();
    }

    [Fact]
    public async Task A_delete_does_not_wait_for_ever_for_a_motorcycle_that_another_request_keeps()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        await using (await HeldTransaction.StartAsync(api, KeepTheMotorcyclesAsync))
        {
            (await DeleteAsync(motorcycle.Id)).AssertRefused(MotorcycleChanged);
        }

        Assert.Equal(OldPlate, await StoredPlateAsync());
        var deleted = await DeleteAsync(motorcycle.Id);
        Assert.True(deleted.Status == HttpStatusCode.OK, deleted.ToString());
    }

    [Fact]
    public async Task A_save_does_not_wait_for_ever_for_a_plate_or_a_driver_that_another_request_is_storing()
    {
        var rentedByTheOther = await api.Client.RegisterMotorcycleAsync("ABC1D01", "MOTO-001");
        var toChange = await api.Client.RegisterMotorcycleAsync("ABC1D02", "MOTO-002");
        var toRent = await api.Client.RegisterMotorcycleAsync("ABC1D03", "MOTO-003");
        var driver = await api.Client.SignUpDriverAsync();
        await using var plate = await HeldTransaction.StartAsync(api, async db =>
        {
            db.Motorcycles.Add(new Motorcycle("MOTO-004", 2030, "Model A", NewPlate, ApiFixture.Today));
            await db.SaveChangesAsync();
        });
        await using var rental = await HeldTransaction.OfARentalAsync(api, driver.Id, rentedByTheOther.Id);

        var watch = Stopwatch.StartNew();
        var answers = await Task.WhenAll(
            ChangePlateAsync(api.Client, toChange.Id, NewPlate),
            api.Client.RentAsync(driver.Id, toRent.Id));
        watch.Stop();

        Assert.All(answers, answer => answer.AssertRefused(MotorcycleChanged));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(8), $"One wait of three seconds expected, not three: {watch.Elapsed}");
    }

    [Fact]
    public async Task The_limit_of_the_waits_of_a_rental_does_not_stay_in_the_connection_that_the_next_request_uses()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        var driver = await api.Client.SignUpDriverAsync();
        await using var host = api.NewHost(b => b.UseSetting("ConnectionStrings:DefaultConnection", api.ConnectionString + ";Maximum Pool Size=1"));
        using var client = host.CreateClient();

        (await client.RentAsync(driver.Id, motorcycle.Id)).AssertCreated();

        await using var scope = host.Services.CreateAsyncScope();
        var limit = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
            .SqlQuery<string>($"SELECT current_setting('lock_timeout') AS \"Value\"").SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("0", limit);
    }

    [Fact]
    public async Task A_rental_with_an_idempotency_key_needs_one_connection()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        var driver = await api.Client.SignUpDriverAsync();
        await using var host = api.NewHost(b => b.UseSetting("ConnectionStrings:DefaultConnection",
            api.ConnectionString + ";Maximum Pool Size=1;Timeout=3"));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("Idempotency-Key", "one-connection");

        var first = await client.RentAsync(driver.Id, motorcycle.Id);
        var repeated = await client.RentAsync(driver.Id, motorcycle.Id);

        first.AssertCreated();
        Assert.Equal(first.Id, repeated.Id);
        Assert.Equal(1, await ActiveRentalsAsync());
    }

    [Fact]
    public async Task A_change_of_plate_whose_answer_is_lost_is_done_and_told_so_by_the_retry()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(OldPlate);
        var lost = new FirstCommitAnswerIsLost();
        await using var host = HostWith(lost);
        using var client = host.CreateClient();

        var change = await ChangePlateAsync(client, motorcycle.Id, NewPlate);

        Assert.True(lost.Lost, "The failure was not injected");
        AssertChanged(change);
        Assert.Equal(NewPlate, await StoredPlateAsync());
    }

    private static Task KeepTheMotorcyclesAsync(AppDbContext db) =>
        db.Database.ExecuteSqlRawAsync("SELECT 1 FROM \"Motorcycles\" FOR UPDATE", TestContext.Current.CancellationToken);

    private WebApplicationFactory<Program> HostWith(IInterceptor interceptor) =>
        api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(interceptor))));

    private static void AssertChanged(Answer change) => Assert.True(change.Status == HttpStatusCode.OK, change.ToString());

    private static async Task<Answer> ChangePlateAsync(HttpClient client, Guid motorcycleId, string plate) =>
        await Answer.FromAsync(await client.PutAsJsonAsync($"/api/admin/motorcycles/{motorcycleId}/plate", new { plate },
            TestContext.Current.CancellationToken));

    private async Task<Answer> DeleteAsync(Guid motorcycleId) =>
        await Answer.FromAsync(await api.Client.DeleteAsync($"/api/admin/motorcycles/{motorcycleId}", TestContext.Current.CancellationToken));

    private Task<string> StoredPlateAsync() =>
        api.OnDatabaseAsync(async db => (await db.Motorcycles.AsNoTracking().SingleAsync()).Plate.Value);

    private Task<int> ActiveRentalsAsync() =>
        api.OnDatabaseAsync(db => db.Rentals.CountAsync(r => r.Status == RentalStatus.Active));
}
