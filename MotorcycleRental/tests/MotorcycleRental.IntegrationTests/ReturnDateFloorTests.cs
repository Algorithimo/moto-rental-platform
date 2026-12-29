using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A return is dated from the day it is registered up to the expected end or, once that has passed, on that day. The rental of 7 days is created on 10 June 2030, starts on
/// the 11th and is expected back on the 18th; the return is sent to a host whose clock is on a later day.
/// </summary>
[Collection(ApiCollection.Name)]
public class ReturnDateFloorTests(ApiFixture api) : IAsyncLifetime
{
    private const string BeforeToday = "Return date cannot be before today. Send today's date or a later one";
    private const string BeforeStart = "Return date cannot be before the rental start date";
    private const string AfterTheLastDay = "Return date cannot be after the expected end of the rental. Send a date up to it, or today's date if it has already passed";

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
        Assert.Null(stored.PenaltyAmount);
        Assert.Null(stored.AdditionalAmount);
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
    [InlineData("2030-06-21", "2030-06-17", null, BeforeToday)]
    [InlineData("2030-06-21", "2030-06-18", null, BeforeToday)]
    [InlineData("2030-06-21", "2030-06-20", null, BeforeToday)]
    [InlineData("2030-06-21", "2030-06-11", null, BeforeToday)]
    [InlineData("2030-06-21", "2030-06-10", null, BeforeStart)]
    [InlineData("2030-06-21", "2030-06-21", 360, null)]
    [InlineData("2030-06-21", "2030-06-22", null, AfterTheLastDay)]
    [InlineData("2030-06-15", "2030-06-14", null, BeforeToday)]
    [InlineData("2030-06-15", "2030-06-15", 138, null)]
    [InlineData("2030-06-10", "2030-06-11", 66, null)]
    [InlineData("2030-06-10", "2030-06-18", 210, null)]
    [InlineData("2030-06-10", "2030-06-19", null, AfterTheLastDay)]
    [InlineData("2030-06-10", "2030-06-20", null, AfterTheLastDay)]
    // The first date whose amount no column holds, and the last of the calendar: the answer is the one of the day after the end
    [InlineData("2030-06-10", "7506-04-08", null, AfterTheLastDay)]
    [InlineData("2030-06-10", "9999-12-31", null, AfterTheLastDay)]
    [InlineData("2030-06-15", "2030-06-18", 210, null)]
    [InlineData("2030-06-15", "2030-06-19", null, AfterTheLastDay)]
    [InlineData("2030-06-18", "2030-06-18", 210, null)]
    [InlineData("2030-06-18", "2030-06-19", null, AfterTheLastDay)]
    [InlineData("2030-06-10", "2030-06-10", null, BeforeStart)]
    [InlineData("2030-06-10", "2030-06-09", null, BeforeStart)]
    public async Task A_return_is_refused_or_charged_by_its_date_and_the_day_of_the_business(
        string today, string declared, int? final, string? sentence)
    {
        var rental = await RentForSevenDaysAsync();
        await using var host = api.HostAt($"{today}T12:00:00Z");
        using var client = host.CreateClient();

        var returned = await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = declared });

        if (final is null)
        {
            returned.AssertRefused(sentence!);
            await AssertStillActiveAsync();
            return;
        }

        Assert.Equal(HttpStatusCode.OK, returned.Status);
        Assert.Equal(final.Value, returned.Amount("finalAmount"));
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(RentalStatus.Completed, stored.Status);
        Assert.Equal(DateTime.Parse(declared, CultureInfo.InvariantCulture), stored.ReturnDate);
        Assert.Equal(final.Value, stored.FinalAmount);
    }

    /// <summary>The instant is 22:00 of the 21st in Brasilia and 10:00 of the 22nd in Tokyo.</summary>
    [Theory]
    [InlineData("America/Sao_Paulo", true)]
    [InlineData("Asia/Tokyo", false)]
    public async Task For_one_instant_a_date_is_today_in_Brasilia_and_yesterday_in_Tokyo(string zone, bool accepted)
    {
        var rental = await RentForSevenDaysAsync();
        await using var host = api.HostAt("2030-06-22T01:00:00Z", zone);
        using var client = host.CreateClient();

        var returned = await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-21" });

        if (accepted)
        {
            Assert.Equal(HttpStatusCode.OK, returned.Status);
            Assert.Equal(360m, returned.Amount("finalAmount"));
        }
        else
        {
            returned.AssertRefused(BeforeToday);
            await AssertStillActiveAsync();
        }
    }

    /// <summary>The same instant: the 22nd is tomorrow for the late rental in Brasilia and today in Tokyo.</summary>
    [Theory]
    [InlineData("America/Sao_Paulo", false)]
    [InlineData("Asia/Tokyo", true)]
    public async Task For_one_instant_tomorrow_in_Brasilia_is_today_in_Tokyo(string zone, bool accepted)
    {
        var rental = await RentForSevenDaysAsync();
        await using var host = api.HostAt("2030-06-22T01:00:00Z", zone);
        using var client = host.CreateClient();

        var returned = await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-22" });

        if (accepted)
        {
            Assert.Equal(HttpStatusCode.OK, returned.Status);
            Assert.Equal(410m, returned.Amount("finalAmount"));
        }
        else
        {
            returned.AssertRefused(AfterTheLastDay);
            await AssertStillActiveAsync();
        }
    }

    [Theory]
    [InlineData("2030-06-17", 186, "Early return detected. A penalty of R$ 6.00 will be applied.")]
    [InlineData("2030-06-18", 210, "Return on expected date. No additional charges.")]
    [InlineData("2030-06-20", 310, "Late return detected. An additional fee of R$ 100.00 will be applied.")]
    [InlineData("2030-06-21", 360, "Late return detected. An additional fee of R$ 150.00 will be applied.")]
    [InlineData("2030-06-22", 410, "Late return detected. An additional fee of R$ 200.00 will be applied.")]
    [InlineData("2030-06-10", null, BeforeStart)]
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
