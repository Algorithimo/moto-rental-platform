using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>Today is 10 June 2030: a rental of 7 days starts on the 11th and is expected back on the 18th.</summary>
[Collection(ApiCollection.Name)]
public class RentalFlowTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task<Answer> RentForSevenDaysAsync() => RentAsync("Days7");

    private async Task<Answer> RentAsync(string plan)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpWithPhotoAsync(cnhType: "A");
        return await api.Client.RentAsync(motorcycle.Id, plan);
    }

    [Fact]
    public async Task A_rental_of_7_days_starts_tomorrow_costs_210_and_is_stored_as_active()
    {
        var rental = await RentForSevenDaysAsync();

        rental.AssertCreated();
        var motorcycle = await api.OnDatabaseAsync(db => db.Motorcycles.Select(m => m.Id).SingleAsync());
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(rental.Id, stored.Id);
        Assert.Equal((motorcycle, RentalPlan.Days7, 30m), (stored.MotorcycleId, stored.Plan, stored.DailyRate));
        Assert.Equal(new DateTime(2030, 6, 11), stored.Period.StartDate);
        Assert.Equal(new DateTime(2030, 6, 18), stored.Period.ExpectedEndDate);
        Assert.Equal(RentalStatus.Active, stored.Status);

        Assert.Equal((motorcycle, "Days7", 30m),
            (rental.Data.GetProperty("motorcycleId").GetGuid(), rental.Data.GetProperty("plan").GetString(), rental.Amount("dailyRate")));
        Assert.Equal(new DateTime(2030, 6, 11), rental.Day("startDate"));
        Assert.Equal(new DateTime(2030, 6, 18), rental.Day("expectedEndDate"));
        Assert.Equal(210m, rental.Amount("totalAmount"));
        Assert.Equal("Active", rental.Data.GetProperty("status").GetString());
        Assert.Equal(("Model A", "ABC1D23"), MotorcycleOf(rental.Data));

        var read = await api.Client.ReadAsync($"/api/rentals/{rental.Id}");
        Assert.Equal(("Active", new DateTime(2030, 6, 11), new DateTime(2030, 6, 18)),
            (read.Data.GetProperty("status").GetString(), read.Day("startDate"), read.Day("expectedEndDate")));
        Assert.Equal(("Model A", "ABC1D23"), MotorcycleOf(read.Data));
        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null),
            (read.Data.GetProperty("returnDate").ValueKind, read.Data.GetProperty("finalAmount").ValueKind));
    }

    private static (string?, string?) MotorcycleOf(JsonElement rental) =>
        (rental.GetProperty("motorcycleModel").GetString(), rental.GetProperty("motorcyclePlate").GetString());

    [Fact]
    public async Task The_return_says_the_motorcycle_and_a_plate_corrected_later_is_the_one_read()
    {
        var rental = await RentForSevenDaysAsync();

        var returned = await api.Client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" });
        Assert.Equal(("Model A", "ABC1D23"), MotorcycleOf(returned.Data));

        var motorcycle = rental.Data.GetProperty("motorcycleId").GetGuid();
        using var corrected = await api.Client.PutAsJsonAsync($"/api/admin/motorcycles/{motorcycle}/plate",
            new { plate = "XYZ9K87" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, corrected.StatusCode);

        var read = await api.Client.ReadAsync($"/api/rentals/{rental.Id}");
        Assert.Equal(("Model A", "XYZ9K87"), MotorcycleOf(read.Data));
    }

    [Fact]
    public async Task Each_creation_gives_the_address_where_its_record_is_read()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpWithPhotoAsync();
        var rental = await api.Client.RentAsync(motorcycle.Id);

        foreach (var created in new[] { motorcycle, driver, rental })
        {
            var read = await api.Client.ReadAsync(created.Location!);
            Assert.True(read.Status == HttpStatusCode.OK, $"{created.Location}: {read}");
            Assert.Equal(created.Id, read.Id);
        }
    }

    [Fact]
    public async Task A_driver_with_category_B_cannot_rent()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync(cnhType: "B");

        var rental = await api.Client.RentAsync(motorcycle.Id);

        rental.AssertRefused("Driver cannot rent. Only drivers with CNH type A or AB are allowed");
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
    }

    private const string NoPhoto = "The photo of your driving licence was not received. Send it before renting";

    private Task<int> RentalsAsync() => api.OnDatabaseAsync(db => db.Rentals.CountAsync());

    /// <summary>The reference cleared, as the migration of #24 left the drivers of before it.</summary>
    private Task<int> ClearPhotoAsync(Guid driver) => api.OnDatabaseAsync(db => db.Database
        .ExecuteSqlAsync($"""UPDATE "Drivers" SET "CNHImageUrl" = NULL WHERE "Id" = {driver}"""));

    [Fact]
    public async Task A_driver_with_no_photo_is_refused_and_rents_after_sending_it()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();

        (await api.Client.RentAsync(motorcycle.Id)).AssertRefused(NoPhoto);

        Assert.Equal(0, await RentalsAsync());
        var available = await api.Client.ReadAsync("/api/motorcycles/available");
        Assert.Equal(motorcycle.Id, Assert.Single(available.Data.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());

        using var notAnImage = new MultipartFormDataContent { { new StringContent("only text"), "file", "cnh.png" } };
        using var refused = await api.Client.PostAsync($"/api/drivers/{driver.Id}/cnh-image", notAnImage, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        (await api.Client.RentAsync(motorcycle.Id)).AssertRefused(NoPhoto);

        await api.Client.SendPhotoAsync(driver.Id);
        var rental = await api.Client.RentAsync(motorcycle.Id);

        rental.AssertCreated();
        Assert.Equal($"/api/rentals/{rental.Id}", rental.Location);
        Assert.Equal(1, await RentalsAsync());
    }

    [Fact]
    public async Task An_active_rental_of_a_driver_with_no_photo_is_returned_and_the_next_one_refused()
    {
        var rental = await RentForSevenDaysAsync();
        await ClearPhotoAsync(rental.Data.GetProperty("driverId").GetGuid());
        var body = new { returnDate = "2030-06-18" };

        Assert.Equal(HttpStatusCode.OK, (await api.Client.ReadAsync($"/api/rentals/{rental.Id}")).Status);
        Assert.Equal(HttpStatusCode.OK, (await api.Client.PostAsync($"/api/rentals/{rental.Id}/simulate-return", body)).Status);
        Assert.Equal(HttpStatusCode.OK, (await api.Client.PostAsync($"/api/rentals/{rental.Id}/return", body)).Status);
        (await api.Client.RentAsync(rental.Data.GetProperty("motorcycleId").GetGuid())).AssertRefused(NoPhoto);

        Assert.Equal(RentalStatus.Completed, (await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync())).Status);
    }

    [Fact]
    public async Task With_several_rules_broken_the_client_is_told_about_the_driver_before_the_motorcycle()
    {
        var rented = await api.Client.RegisterMotorcycleAsync();
        var renting = await api.Client.SignUpWithPhotoAsync();
        (await api.Client.RentAsync(rented.Id)).AssertCreated();
        using var personOfCategoryB = api.Person(2);
        using var personWhoIsFree = api.Person(3);
        var categoryB = await personOfCategoryB.SignUpDriverAsync("B", "98765432000110", "10987654321");
        var free = await personWhoIsFree.SignUpWithPhotoAsync("A", "11222333000181", "11122233344");
        using var personWithNoPhoto = api.Person(5);
        (await personWithNoPhoto.SignUpDriverAsync("A", "22333444000181", "22233344455")).AssertCreated();
        var unknown = Guid.NewGuid();
        // the active rental is told before the missing photo
        await ClearPhotoAsync(renting.Id);

        using var personWhoIsNotADriver = api.Person(4);
        (await personWhoIsNotADriver.RentAsync(unknown)).AssertRefused("Register as a driver before renting");
        foreach (var motorcycle in new[] { unknown, rented.Id })
        {
            (await personOfCategoryB.RentAsync(motorcycle)).AssertRefused("Driver cannot rent. Only drivers with CNH type A or AB are allowed");
            (await api.Client.RentAsync(motorcycle)).AssertRefused("Driver already has an active rental");
            (await personWithNoPhoto.RentAsync(motorcycle)).AssertRefused(NoPhoto);
        }
        (await personWhoIsFree.RentAsync(unknown)).AssertNotFound("Motorcycle not found");
        (await personWhoIsFree.RentAsync(rented.Id)).AssertRefused("Motorcycle is not available");

        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
    }

    [Theory]
    [InlineData("2030-06-15", 18, 0, 138)]
    [InlineData("2030-06-18", 0, 0, 210)]
    [InlineData("2030-06-20", 0, 100, 310)]
    public async Task A_simulated_return_shows_the_amount_and_stores_nothing(string returnDate, decimal penalty, decimal additional, decimal final)
    {
        var rental = await RentForSevenDaysAsync();

        var simulation = await api.Client.PostAsync($"/api/rentals/{rental.Id}/simulate-return", new { returnDate });

        Assert.Equal(HttpStatusCode.OK, simulation.Status);
        Assert.Equal(penalty, simulation.Amount("penaltyAmount"));
        Assert.Equal(additional, simulation.Amount("additionalAmount"));
        Assert.Equal(final, simulation.Amount("finalAmount"));

        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(RentalStatus.Active, stored.Status);
        Assert.Null(stored.FinalAmount);
    }

    [Fact]
    public async Task A_return_2_days_late_charges_310_and_completes_the_rental()
    {
        var rental = await RentForSevenDaysAsync();
        await using var host = api.HostAt("2030-06-20T12:00:00Z");
        using var client = host.CreateClient();

        var returned = await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-20" });

        Assert.Equal(HttpStatusCode.OK, returned.Status);
        Assert.Equal(310m, returned.Amount("finalAmount"));
        Assert.Equal(100m, returned.Amount("additionalAmount"));
        Assert.Equal(0m, returned.Amount("penaltyAmount"));
        Assert.Equal("Completed", returned.Data.GetProperty("status").GetString());
        Assert.Equal(new DateTime(2030, 6, 20), returned.Day("endDate"));

        var read = await api.Client.ReadAsync($"/api/rentals/{rental.Id}");
        Assert.Equal(("Completed", new DateTime(2030, 6, 20), 100m, 310m),
            (read.Data.GetProperty("status").GetString(), read.Day("returnDate"), read.Amount("additionalAmount"), read.Amount("finalAmount")));

        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(RentalStatus.Completed, stored.Status);
        Assert.Equal(310m, stored.FinalAmount);
        Assert.Equal(new DateTime(2030, 6, 20), stored.Period.EndDate);
    }

    private async Task<Answer> RentedAndReturnedOn18JuneAsync()
    {
        var rental = await RentForSevenDaysAsync();
        Assert.Equal(HttpStatusCode.OK, (await api.Client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" })).Status);
        return rental;
    }

    private async Task AssertReturnedOn18JuneAsync()
    {
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal((RentalStatus.Completed, new DateTime(2030, 6, 18), 210m), (stored.Status, stored.ReturnDate, stored.FinalAmount));
    }

    [Fact]
    public async Task The_simulation_of_a_returned_rental_is_refused()
    {
        var rental = await RentedAndReturnedOn18JuneAsync();

        var simulation = await api.Client.PostAsync($"/api/rentals/{rental.Id}/simulate-return", new { returnDate = "2030-06-20" });

        simulation.AssertRefused("Rental is not active");
        await AssertReturnedOn18JuneAsync();
    }

    /// <summary>The answer of the first was lost, and it had no key.</summary>
    [Fact]
    public async Task A_return_repeated_with_no_key_is_refused_and_the_list_shows_the_rental_completed()
    {
        var rental = await RentedAndReturnedOn18JuneAsync();

        var repeated = await api.Client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" });

        repeated.AssertRefused("Rental is not active");
        var listed = await api.Client.OnlyRentalOfAsync(rental.Data.GetProperty("driverId").GetGuid());
        Assert.Equal((rental.Id, "Completed", 210m),
            (listed.GetProperty("id").GetGuid(), listed.GetProperty("status").GetString(), listed.GetProperty("finalAmount").GetDecimal()));
    }

    [Fact]
    public async Task A_second_return_on_another_day_is_refused_and_the_first_amount_stays()
    {
        var rental = await RentedAndReturnedOn18JuneAsync();
        await using var host = api.HostAt("2030-06-20T12:00:00Z");
        using var client = host.CreateClient();

        var second = await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-20" });

        await AssertReturnedOn18JuneAsync();
        second.AssertRefused("Rental is not active");
    }

    [Theory]
    [InlineData("2030-06-15", 120)]
    [InlineData("2030-06-18", 210)]
    [InlineData("2030-06-20", 210)]
    public async Task The_amounts_of_a_simulated_return_add_up_to_the_final_amount(string returnDate, decimal baseAmount)
    {
        var rental = await RentForSevenDaysAsync();

        var simulation = await api.Client.PostAsync($"/api/rentals/{rental.Id}/simulate-return", new { returnDate });

        Assert.Equal(HttpStatusCode.OK, simulation.Status);
        Assert.Equal(baseAmount, simulation.Amount("baseAmount"));
        Assert.Equal(
            simulation.Amount("finalAmount"),
            simulation.Amount("baseAmount") + simulation.Amount("penaltyAmount") + simulation.Amount("additionalAmount"));
    }

    [Theory]
    [InlineData("Days7", 30, 36, 66)]
    [InlineData("Days15", 28, 156.80, 184.80)]
    [InlineData("Days30", 22, 0, 22)]
    [InlineData("Days45", 20, 0, 20)]
    [InlineData("Days50", 18, 0, 18)]
    public async Task A_return_on_the_first_day_answers_and_stores_what_its_simulation_said(
        string plan, decimal baseAmount, decimal penalty, decimal final)
    {
        var rental = await RentAsync(plan);
        await using var host = api.HostAt("2030-06-11T12:00:00Z");
        using var client = host.CreateClient();
        var body = new { returnDate = "2030-06-11" };

        var simulation = await client.PostAsync($"/api/rentals/{rental.Id}/simulate-return", body);
        var returned = await client.PostAsync($"/api/rentals/{rental.Id}/return", body);

        Assert.Equal(HttpStatusCode.OK, simulation.Status);
        Assert.Equal(1, simulation.Data.GetProperty("totalDays").GetInt32());
        Assert.Equal(baseAmount, simulation.Amount("baseAmount"));
        Assert.Equal(penalty, simulation.Amount("penaltyAmount"));
        Assert.Equal(0m, simulation.Amount("additionalAmount"));
        Assert.Equal(final, simulation.Amount("finalAmount"));

        Assert.Equal(HttpStatusCode.OK, returned.Status);
        Assert.Equal(penalty, returned.Amount("penaltyAmount"));
        Assert.Equal(0m, returned.Amount("additionalAmount"));
        Assert.Equal(final, returned.Amount("finalAmount"));
        // the answer of the return has no base amount
        Assert.Equal(baseAmount, returned.Amount("finalAmount") - returned.Amount("penaltyAmount") - returned.Amount("additionalAmount"));

        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(RentalStatus.Completed, stored.Status);
        Assert.Equal(penalty, stored.PenaltyAmount);
        Assert.Equal(final, stored.FinalAmount);
        Assert.Equal(new DateTime(2030, 6, 11), stored.ReturnDate);
    }

    /// <summary>A rental of 30 days completed on its first day before #257 was stored with a final amount of 0.</summary>
    [Fact]
    public async Task A_rental_completed_before_the_rule_is_read_with_the_amount_it_was_charged()
    {
        var rental = await RentAsync("Days30");
        await using var host = api.HostAt("2030-06-11T12:00:00Z");
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-11" })).Status);
        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlRawAsync(
            """UPDATE "Rentals" SET "FinalAmount" = 0, "PenaltyAmount" = 0"""));

        var read = await api.Client.ReadAsync($"/api/rentals/{rental.Id}");
        var listed = await api.Client.ReadAsync($"/api/rentals/driver/{rental.Data.GetProperty("driverId").GetGuid()}");

        Assert.Equal(0m, read.Amount("finalAmount"));
        Assert.Equal(0m, Assert.Single(listed.Data.GetProperty("items").EnumerateArray()).GetProperty("finalAmount").GetDecimal());
    }

    [Theory]
    [InlineData("return", "{}")]
    [InlineData("return", "{\"returnDate\":null}")]
    [InlineData("simulate-return", "{}")]
    [InlineData("simulate-return", "{\"returnDate\":null}")]
    public async Task A_return_with_no_date_is_refused_and_the_rental_stays_active(string action, string body)
    {
        var rental = await RentForSevenDaysAsync();

        var answer = await api.Client.PostAsync($"/api/rentals/{rental.Id}/{action}", System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(body));

        answer.AssertInvalid("returnDate", "Return date is required");

        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(RentalStatus.Active, stored.Status);
        Assert.Null(stored.FinalAmount);
    }
}
