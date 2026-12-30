using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The operations on one driver or one motorcycle read the record without its history of rentals (#255). The change of
/// a plate reads the active rental, and the removal asks whether a rental exists, both after the lock (ADR 0011).
/// </summary>
[Collection(ApiCollection.Name)]
public class ReadWithoutRentalsTests(ApiFixture api) : IAsyncLifetime
{
    private const string OldPlate = "ABC1D23";
    private const string NewPlate = "DEF4G56";
    private const string HasRecords = "Motorcycle cannot be deleted because it has rental records";

    private readonly DatabaseTrips _trips = new();
    // One for the class: EF Core builds an internal service provider for each instance of this kind of interceptor,
    // and fails after twenty. The tests of the collection do not run in parallel.
    private static readonly RentalsRead _rentalsRead = new();

    public async ValueTask InitializeAsync()
    {
        _rentalsRead.Reset();
        await api.ResetAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("driver by id")]
    [InlineData("driver by identifier")]
    [InlineData("motorcycle by id")]
    [InlineData("licence photo")]
    [InlineData("change of plate")]
    [InlineData("removal")]
    public async Task An_operation_on_one_record_reads_none_of_its_finished_rentals(string operation)
    {
        var (driver, motorcycle) = await StoreAsync(finished: 3);
        await using var host = ObservedHost();
        using var client = host.CreateClient();

        var answer = operation switch
        {
            "driver by id" => await client.ReadAsync($"/api/drivers/{driver}"),
            "driver by identifier" => await client.ReadAsync($"/api/drivers/by-identifier/{driver}"),
            "motorcycle by id" => await client.ReadAsync($"/api/admin/motorcycles/{motorcycle}"),
            "licence photo" => await SendPhotoAsync(client, driver),
            "change of plate" => await ChangePlateAsync(client, motorcycle),
            _ => await RemoveAsync(client, motorcycle)
        };

        if (operation == "removal") answer.AssertRefused(HasRecords);
        else Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
        Assert.Equal(0, _rentalsRead.Count);
    }

    [Theory]
    [InlineData("driver by id", "SELECT Drivers")]
    [InlineData("driver by identifier", "SELECT Drivers")]
    [InlineData("motorcycle by id", "SELECT Motorcycles")]
    public async Task Reading_one_record_makes_one_trip(string operation, string trip)
    {
        var (driver, motorcycle) = await StoreAsync(finished: 3);
        await using var host = ObservedHost();
        using var client = host.CreateClient();
        _trips.Take();

        var answer = await client.ReadAsync(operation switch
        {
            "driver by id" => $"/api/drivers/{driver}",
            "driver by identifier" => $"/api/drivers/by-identifier/{driver}",
            _ => $"/api/admin/motorcycles/{motorcycle}"
        });

        Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
        Assert.Equal([trip], _trips.Take());
    }

    [Fact]
    public async Task A_rented_motorcycle_with_finished_rentals_refuses_a_new_plate_and_reads_only_the_active_rental()
    {
        var (_, motorcycle) = await StoreAsync(finished: 3, active: true);
        await using var host = ObservedHost();
        using var client = host.CreateClient();

        var answer = await ChangePlateAsync(client, motorcycle);

        answer.AssertRefused("Cannot update plate while motorcycle has active rentals");
        Assert.Equal(OldPlate, await StoredPlateAsync());
        Assert.Equal(1, _rentalsRead.Count);
    }

    [Fact]
    public async Task A_motorcycle_with_finished_rentals_only_accepts_a_new_plate()
    {
        var (_, motorcycle) = await StoreAsync(finished: 3);

        var answer = await ChangePlateAsync(api.Client, motorcycle);

        Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
        Assert.Equal(NewPlate, await StoredPlateAsync());
    }

    [Fact]
    public async Task A_motorcycle_with_finished_rentals_only_is_not_removed_and_no_delete_is_sent()
    {
        var (_, motorcycle) = await StoreAsync(finished: 3);
        await using var host = ObservedHost();
        using var client = host.CreateClient();
        _trips.Take();

        var answer = await RemoveAsync(client, motorcycle);

        answer.AssertRefused(HasRecords);
        Assert.DoesNotContain(_trips.Take(), trip => trip.StartsWith("DELETE", StringComparison.Ordinal));
        Assert.Equal((1, 3), await api.OnDatabaseAsync(async db =>
            (await db.Motorcycles.CountAsync(), await db.Rentals.CountAsync())));
    }

    [Fact]
    public async Task A_removal_that_waited_for_a_rental_is_refused_by_the_check_and_no_delete_is_sent()
    {
        var (driver, motorcycle) = await StoreAsync(finished: 0);
        await using var host = ObservedHost();
        using var client = host.CreateClient();
        await using var rental = await HeldTransaction.OfARentalAsync(api, driver, motorcycle);
        _trips.Take();

        var removal = RemoveAsync(client, motorcycle);
        await api.UntilWaitingForALockAsync();
        await rental.CommitAsync();

        (await removal).AssertRefused(HasRecords);
        Assert.DoesNotContain(_trips.Take(), trip => trip.StartsWith("DELETE", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_removal_reads_the_motorcycle_and_asks_for_rentals_in_one_trip_after_the_lock()
    {
        var (_, motorcycle) = await StoreAsync(finished: 0);
        await using var host = ObservedHost();
        using var client = host.CreateClient();
        _trips.Take();

        var answer = await RemoveAsync(client, motorcycle);

        Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
        // The tables of the reading are not asserted: they are listed in the order of the text, which may change
        Assert.Equal(["LOCK Motorcycles", "SELECT", "SAVEPOINT", "DELETE Motorcycles", "RELEASE SAVEPOINT", "COMMIT"],
            _trips.Take().Select(trip => trip.StartsWith("SELECT", StringComparison.Ordinal) ? "SELECT" : trip));
    }

    /// <summary>One driver and one motorcycle, with rentals between them that were returned, and one that was not.</summary>
    private async Task<(Guid Driver, Guid Motorcycle)> StoreAsync(int finished, bool active = false)
    {
        var driver = new Driver(TestIssuer.Person(1), "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901",
            CNHType.A, ApiFixture.Today);
        driver.UpdateCNHImage("cnh/photo.png");
        var motorcycle = new Motorcycle("MOTO-001", 2024, "Model A", OldPlate, ApiFixture.Today);
        await api.OnDatabaseAsync(async db =>
        {
            db.Add(driver);
            db.Add(motorcycle);
            await db.SaveChangesAsync();
            // A driver has one active rental at a time, so each one is returned before the next is created
            for (var i = 0; i < finished; i++)
            {
                var rental = Rental.Create(driver, motorcycle, RentalPlan.Days7, ApiFixture.Today);
                rental.ProcessReturn(ApiFixture.Today.AddDays(8), ApiFixture.Today);
                db.Add(rental);
                await db.SaveChangesAsync();
            }

            if (!active) return;
            db.Add(Rental.Create(driver, motorcycle, RentalPlan.Days7, ApiFixture.Today));
            await db.SaveChangesAsync();
        });
        return (driver.Id, motorcycle.Id);
    }

    private WebApplicationFactory<Program> ObservedHost() => api.NewHost(b => b.ConfigureTestServices(services =>
        services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors([.. _trips.Interceptors, _rentalsRead]))));

    private Task<string> StoredPlateAsync() =>
        api.OnDatabaseAsync(async db => (await db.Motorcycles.AsNoTracking().SingleAsync()).Plate.Value);

    private static async Task<Answer> ChangePlateAsync(HttpClient client, Guid motorcycle) => await Answer.FromAsync(
        await client.PutAsJsonAsync($"/api/admin/motorcycles/{motorcycle}/plate", new { plate = NewPlate },
            TestContext.Current.CancellationToken));

    private static async Task<Answer> RemoveAsync(HttpClient client, Guid motorcycle) => await Answer.FromAsync(
        await client.DeleteAsync($"/api/admin/motorcycles/{motorcycle}", TestContext.Current.CancellationToken));

    private static async Task<Answer> SendPhotoAsync(HttpClient client, Guid driver)
    {
        using var file = new ByteArrayContent(Photos.Png);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent();
        form.Add(file, "file", "licence.png");

        return await Answer.FromAsync(
            await client.PostAsync($"/api/drivers/{driver}/cnh-image", form, TestContext.Current.CancellationToken));
    }
}
