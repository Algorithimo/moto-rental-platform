using System.Net;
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

    private async Task<Answer> RentForSevenDaysAsync()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync(cnhType: "A");
        return await api.Client.RentAsync(driver.Id, motorcycle.Id, "Days7");
    }

    [Fact]
    public async Task A_rental_of_7_days_starts_tomorrow_costs_210_and_is_stored_as_active()
    {
        var rental = await RentForSevenDaysAsync();

        Assert.Equal(HttpStatusCode.OK, rental.Status);
        Assert.Equal(new DateTime(2030, 6, 11), rental.Day("startDate"));
        Assert.Equal(new DateTime(2030, 6, 18), rental.Day("expectedEndDate"));
        Assert.Equal(210m, rental.Amount("totalAmount"));
        Assert.Equal("Active", rental.Data.GetProperty("status").GetString());

        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(rental.Id, stored.Id);
        Assert.Equal(new DateTime(2030, 6, 11), stored.Period.StartDate);
        Assert.Equal(new DateTime(2030, 6, 18), stored.Period.ExpectedEndDate);
        Assert.Equal(RentalStatus.Active, stored.Status);
    }

    [Fact]
    public async Task A_driver_with_category_B_cannot_rent()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync(cnhType: "B");

        var rental = await api.Client.RentAsync(driver.Id, motorcycle.Id);

        Assert.Equal(HttpStatusCode.BadRequest, rental.Status);
        Assert.Equal(["Driver cannot rent. Only drivers with CNH type A or AB are allowed"], rental.Errors);
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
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

        var returned = await api.Client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-20" });

        Assert.Equal(HttpStatusCode.OK, returned.Status);
        Assert.Equal(310m, returned.Amount("finalAmount"));
        Assert.Equal(100m, returned.Amount("additionalAmount"));
        Assert.Equal(0m, returned.Amount("penaltyAmount"));
        Assert.Equal("Completed", returned.Data.GetProperty("status").GetString());
        Assert.Equal(new DateTime(2030, 6, 20), returned.Day("endDate"));

        var read = await api.Client.ReadAsync($"/api/rentals/{rental.Id}");
        Assert.Equal(310m, read.Amount("finalAmount"));

        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(RentalStatus.Completed, stored.Status);
        Assert.Equal(310m, stored.FinalAmount);
        Assert.Equal(new DateTime(2030, 6, 20), stored.Period.EndDate);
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
    [InlineData("return", "{}")]
    [InlineData("return", "{\"returnDate\":null}")]
    [InlineData("simulate-return", "{}")]
    [InlineData("simulate-return", "{\"returnDate\":null}")]
    public async Task A_return_with_no_date_is_refused_and_the_rental_stays_active(string action, string body)
    {
        var rental = await RentForSevenDaysAsync();

        var answer = await api.Client.PostAsync($"/api/rentals/{rental.Id}/{action}", System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(body));

        Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
        Assert.Equal(["Return date is required"], answer.Errors);

        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(RentalStatus.Active, stored.Status);
        Assert.Null(stored.FinalAmount);
    }
}
