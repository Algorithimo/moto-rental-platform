using System.Net;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A return is dated on the day it is registered or later. The rental of 7 days is created on 10 June 2030, starts on
/// the 11th and is expected back on the 18th; the return is sent to a host whose clock is on a later day.
/// </summary>
[Collection(ApiCollection.Name)]
public class ReturnDateFloorTests(ApiFixture api) : IAsyncLifetime
{
    private const string BeforeToday = "Return date cannot be before today. Send today's date or a later one";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<Answer> RentForSevenDaysAsync()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        var rental = await api.Client.RentAsync(driver.Id, motorcycle.Id, "Days7");
        rental.AssertCreated();
        return rental;
    }

    private async Task AssertStillActiveAsync()
    {
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(RentalStatus.Active, stored.Status);
        Assert.Null(stored.ReturnDate);
        Assert.Null(stored.FinalAmount);
    }

    [Fact]
    public async Task A_late_rental_returned_with_a_date_before_today_is_refused_and_stays_active()
    {
        var rental = await RentForSevenDaysAsync();
        await using var host = api.HostAt("2030-06-21T12:00:00Z");
        using var client = host.CreateClient();

        var refused = await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" });

        refused.AssertRefused(BeforeToday);
        await AssertStillActiveAsync();
    }

    [Theory]
    [InlineData("2030-06-17", 186, "Early return detected. A penalty of R$ 6.00 will be applied.")]
    [InlineData("2030-06-18", 210, "Return on expected date. No additional charges.")]
    [InlineData("2030-06-20", 310, "Late return detected. An additional fee of R$ 100.00 will be applied.")]
    [InlineData("2030-06-21", 360, "Late return detected. An additional fee of R$ 150.00 will be applied.")]
    [InlineData("2030-06-22", 410, "Late return detected. An additional fee of R$ 200.00 will be applied.")]
    [InlineData("2030-06-10", null, "Return date cannot be before the rental start date")]
    public async Task A_simulated_return_answers_as_before_whatever_the_day_of_the_business(string date, int? final, string sentence)
    {
        var rental = await RentForSevenDaysAsync();
        await using var host = api.HostAt("2030-06-21T12:00:00Z");
        using var client = host.CreateClient();

        var simulation = await client.PostAsync($"/api/rentals/{rental.Id}/simulate-return", new { returnDate = date });

        if (final is null) simulation.AssertRefused(sentence);
        else
        {
            Assert.Equal(HttpStatusCode.OK, simulation.Status);
            Assert.Equal(final.Value, simulation.Amount("finalAmount"));
            Assert.Equal(sentence, simulation.Data.GetProperty("message").GetString());
        }
        await AssertStillActiveAsync();
    }
}
