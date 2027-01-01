using System.Net;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Pricing;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What a driver sees before renting: the motorcycles with no active rental and the plans.</summary>
[Collection(ApiCollection.Name)]
public class AvailableAndPlansTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static string[] Plates(Answer answer) =>
        answer.Data.GetProperty("items").EnumerateArray().Select(m => m.GetProperty("plate").GetString()!).ToArray();

    [Fact]
    public async Task With_no_motorcycle_registered_the_available_list_is_empty()
    {
        var answer = await api.Client.ReadAsync("/api/motorcycles/available");

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Empty(Plates(answer));
        Assert.Equal(0, answer.Data.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task A_registered_motorcycle_with_no_rental_is_listed_as_available()
    {
        await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23");

        var answer = await api.Client.ReadAsync("/api/motorcycles/available");

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Equal(["ABC1D23"], Plates(answer));
        Assert.Equal(1, answer.Data.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task A_motorcycle_with_an_active_rental_is_not_listed_but_the_others_are()
    {
        var rented = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-001");
        await api.Client.RegisterMotorcycleAsync(plate: "XYZ9K87", identifier: "MOTO-002");
        var driver = await api.Client.SignUpWithPhotoAsync(cnhType: "A");
        var rental = await api.Client.RentAsync(rented.Id);
        rental.AssertCreated();

        var answer = await api.Client.ReadAsync("/api/motorcycles/available");

        Assert.Equal(["XYZ9K87"], Plates(answer));
        Assert.Equal(1, answer.Data.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task A_motorcycle_whose_rental_was_returned_is_listed_again()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23");
        var driver = await api.Client.SignUpWithPhotoAsync(cnhType: "A");
        var rental = await api.Client.RentAsync(motorcycle.Id);
        Assert.Empty(Plates(await api.Client.ReadAsync("/api/motorcycles/available")));

        var returned = await api.Client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" });
        Assert.Equal(HttpStatusCode.OK, returned.Status);

        var answer = await api.Client.ReadAsync("/api/motorcycles/available");

        Assert.Equal(["ABC1D23"], Plates(answer));
    }

    [Fact]
    public async Task The_plans_are_the_five_of_the_domain_with_the_values_the_rental_uses()
    {
        var answer = await api.Client.ReadAsync("/api/rentals/plans");

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        var plans = answer.Data.EnumerateArray().ToArray();
        Assert.Equal(5, plans.Length);
        Assert.Equal(
            ["Days7", "Days15", "Days30", "Days45", "Days50"],
            plans.Select(p => p.GetProperty("plan").GetString()!).ToArray());

        for (var i = 0; i < plans.Length; i++)
        {
            var terms = RentalPlanCatalog.All[i];
            Assert.Equal(terms.Days, plans[i].GetProperty("days").GetInt32());
            Assert.Equal(terms.DailyRate, plans[i].GetProperty("dailyRate").GetDecimal());
            Assert.Equal(terms.TotalAmount, plans[i].GetProperty("totalAmount").GetDecimal());
            Assert.Equal(terms.EarlyReturnPenaltyRate * 100, plans[i].GetProperty("earlyReturnPenaltyPercent").GetDecimal());
            Assert.Equal(terms.ExtraDayCharge, plans[i].GetProperty("extraDayCharge").GetDecimal());
        }

        // Today is 10 June 2030
        Assert.All(plans, p => Assert.Equal("2030-06-11T00:00:00", p.GetProperty("startDate").GetString()));
        Assert.Equal(
            ["2030-06-18T00:00:00", "2030-06-26T00:00:00", "2030-07-11T00:00:00", "2030-07-26T00:00:00", "2030-07-31T00:00:00"],
            plans.Select(p => p.GetProperty("expectedEndDate").GetString()!).ToArray());

        // The fixed examples of the rules: 7 days at 30 with 20% and 15 days at 28 with 40%, 50 per extra day
        Assert.Equal(30m, plans[0].GetProperty("dailyRate").GetDecimal());
        Assert.Equal(20m, plans[0].GetProperty("earlyReturnPenaltyPercent").GetDecimal());
        Assert.Equal(40m, plans[1].GetProperty("earlyReturnPenaltyPercent").GetDecimal());
        Assert.Equal(0m, plans[4].GetProperty("earlyReturnPenaltyPercent").GetDecimal());
        Assert.All(plans, p => Assert.Equal(50m, p.GetProperty("extraDayCharge").GetDecimal()));
    }

    [Fact]
    public async Task The_plan_a_driver_is_shown_is_the_plan_the_rental_charges()
    {
        var plans = (await api.Client.ReadAsync("/api/rentals/plans")).Data.EnumerateArray().ToArray();
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpWithPhotoAsync(cnhType: "A");

        var shown = plans.Single(p => p.GetProperty("plan").GetString() == "Days15");
        var rental = await api.Client.RentAsync(motorcycle.Id, "Days15");

        Assert.Equal(shown.GetProperty("dailyRate").GetDecimal(), rental.Amount("dailyRate"));
        Assert.Equal(shown.GetProperty("totalAmount").GetDecimal(), rental.Amount("totalAmount"));
        Assert.Equal(
            (shown.GetProperty("startDate").GetString(), shown.GetProperty("expectedEndDate").GetString()),
            (rental.Data.GetProperty("startDate").GetString(), rental.Data.GetProperty("expectedEndDate").GetString()));
    }
}
