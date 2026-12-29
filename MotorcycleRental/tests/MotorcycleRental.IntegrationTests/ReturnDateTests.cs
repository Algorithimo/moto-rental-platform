using System.Net;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A return date is a day of the calendar. Today is 10 June 2030: a rental of 7 days starts on the 11th and is
/// expected back on the 18th.
/// </summary>
[Collection(ApiCollection.Name)]
public class ReturnDateTests(ApiFixture api) : IAsyncLifetime
{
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

    private Task<Answer> SendAsync(Answer rental, string action, string returnDate) =>
        api.Client.PostAsync($"/api/rentals/{rental.Id}/{action}", new { returnDate });

    [Theory]
    [InlineData("2030-06-18")]
    [InlineData("2030-06-18T00:00:00")]
    [InlineData("2030-06-18T10:00:00")]
    [InlineData("2030-06-18T23:59:59")]
    [InlineData("2030-06-18T10:00:00Z")]
    [InlineData("2030-06-18T10:00:00-03:00")]
    public async Task The_return_and_the_later_read_answer_the_same_return_date(string sent)
    {
        var rental = await RentForSevenDaysAsync();

        var returned = await SendAsync(rental, "return", sent);
        var read = await api.Client.ReadAsync($"/api/rentals/{rental.Id}");

        Assert.Equal("2030-06-18T00:00:00", returned.Data.GetProperty("returnDate").GetString());
        Assert.Equal("2030-06-18T00:00:00", read.Data.GetProperty("returnDate").GetString());
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(new DateTime(2030, 6, 18), stored.ReturnDate);
    }

    [Theory]
    [InlineData("2030-06-18")]
    [InlineData("2030-06-18T00:00:00")]
    [InlineData("2030-06-18T10:00:00")]
    [InlineData("2030-06-18T23:59:59")]
    [InlineData("2030-06-18T10:00:00Z")]
    [InlineData("2030-06-18T10:00:00-03:00")]
    public async Task A_simulated_return_answers_the_day_of_the_date_sent(string sent)
    {
        var rental = await RentForSevenDaysAsync();

        var simulation = await SendAsync(rental, "simulate-return", sent);

        Assert.Equal("2030-06-18T00:00:00", simulation.Data.GetProperty("returnDate").GetString());
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Null(stored.ReturnDate);
    }

    [Theory]
    [InlineData("2030-06-16T10:00:00", 12, 0, 162, "Early return detected. A penalty of R$ 12.00 will be applied.")]
    [InlineData("2030-06-18T23:59:59", 0, 0, 210, "Return on expected date. No additional charges.")]
    [InlineData("2030-06-18T10:00:00Z", 0, 0, 210, "Return on expected date. No additional charges.")]
    [InlineData("2030-06-20T10:00:00-03:00", 0, 100, 310, "Late return detected. An additional fee of R$ 100.00 will be applied.")]
    [InlineData("2030-06-11T23:59:59", 36, 0, 66, "Early return detected. A penalty of R$ 36.00 will be applied.")]
    public async Task A_return_sent_with_an_hour_has_the_amounts_status_and_sentence_of_its_day(
        string sent, decimal penalty, decimal additional, decimal final, string sentence)
    {
        var rental = await RentForSevenDaysAsync();

        // A date after the expected end is accepted only on that day
        await using var host = api.HostAt($"{sent[..10]}T12:00:00Z");
        using var client = host.CreateClient();

        var simulation = await client.PostAsync($"/api/rentals/{rental.Id}/simulate-return", new { returnDate = sent });
        var returned = await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = sent });

        Assert.Equal(HttpStatusCode.OK, simulation.Status);
        Assert.Equal(HttpStatusCode.OK, returned.Status);
        foreach (var answer in new[] { simulation, returned })
        {
            Assert.Equal(penalty, answer.Amount("penaltyAmount"));
            Assert.Equal(additional, answer.Amount("additionalAmount"));
            Assert.Equal(final, answer.Amount("finalAmount"));
        }
        Assert.Equal(sentence, simulation.Data.GetProperty("message").GetString());
        Assert.Equal("Completed", returned.Data.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("simulate-return")]
    [InlineData("return")]
    public async Task A_return_dated_the_day_before_the_start_is_refused_with_an_hour_too(string action)
    {
        var rental = await RentForSevenDaysAsync();

        var refused = await SendAsync(rental, action, "2030-06-10T23:59:59");

        refused.AssertRefused("Return date cannot be before the rental start date");
    }
}
