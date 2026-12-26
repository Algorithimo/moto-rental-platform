using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The day of the business comes from the setting "Business:TimeZone", not from the machine. A test proves it with two
/// zones for the same instant: a rule that asked the machine would answer the same for both.
/// </summary>
[Collection(ApiCollection.Name)]
public class BusinessDayTests(ApiFixture api) : IAsyncLifetime
{
    private const string Brasilia = "America/Sao_Paulo";
    private const string Tokyo = "Asia/Tokyo";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>The API at an instant, in the time zone of the clock that its start registered.</summary>
    private WebApplicationFactory<Program> HostAt(string instant, string? zone = null) => api.NewHost(b =>
    {
        if (zone is not null) b.UseSetting("Business:TimeZone", zone);
        b.ConfigureTestServices(services =>
        {
            var registered = services.Single(s => s.ServiceType == typeof(TimeProvider)).ImplementationInstance as TimeProvider;
            Assert.True(registered is not null, "The API is expected to register its clock as an instance: this test reads the time zone from it");
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedClock(DateTimeOffset.Parse(instant), registered.LocalTimeZone));
        });
    });

    private static async Task<Answer> RentForSevenDaysAsync(HttpClient client)
    {
        var motorcycle = await client.RegisterMotorcycleAsync(year: 2026);
        var driver = await client.SignUpDriverAsync();
        var rental = await client.RentAsync(driver.Id, motorcycle.Id, "Days7");
        rental.AssertCreated();
        return rental;
    }

    [Theory]
    [InlineData(null, "2026-12-25T00:00:00", "2027-01-01T00:00:00")]
    [InlineData(Brasilia, "2026-12-25T00:00:00", "2027-01-01T00:00:00")]
    [InlineData(Tokyo, "2026-12-26T00:00:00", "2027-01-02T00:00:00")]
    public async Task A_rental_starts_on_the_next_day_of_the_zone_of_the_business_and_its_dates_have_no_offset(string? zone, string start, string end)
    {
        await using var host = HostAt("2026-12-25T00:30:00Z", zone);
        using var client = host.CreateClient();

        var rental = await RentForSevenDaysAsync(client);

        Assert.Equal(start, rental.Data.GetProperty("startDate").GetString());
        Assert.Equal(end, rental.Data.GetProperty("expectedEndDate").GetString());
        var read = await client.ReadAsync($"/api/rentals/{rental.Id}");
        Assert.Equal(start, read.Data.GetProperty("startDate").GetString());
    }

    [Theory]
    [InlineData("Nowhere/Land")]
    [InlineData("")]
    public async Task An_unknown_time_zone_stops_the_start_and_names_the_setting(string zone)
    {
        await using var host = api.NewHost(b => b.UseSetting("Business:TimeZone", zone));

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains($"The setting Business:TimeZone is '{zone}'", error.ToString());
        Assert.Contains("America/Sao_Paulo", error.ToString());
    }

    /// <summary>The last day of the plan is 1 January 2027 in Brasilia; at 22:00 there it is already the 2nd in UTC and in Tokyo.</summary>
    [Theory]
    [InlineData(Brasilia, "2027-01-01", 0)]
    [InlineData(Brasilia, "2027-01-01T22:00:00", 0)]
    [InlineData(Brasilia, "2027-01-01T22:00:00-03:00", 0)]
    [InlineData(Brasilia, "2027-01-02T10:00:00+09:00", 0)]
    [InlineData(Brasilia, "2027-01-02T00:00:00-03:00", 50)]
    [InlineData(Tokyo, "2027-01-02T10:00:00+09:00", 0)]
    [InlineData(Tokyo, "2027-01-02T22:00:00-03:00", 50)]
    // one that ends in Z is the day as written, and not the day that moment is in the zone of the business
    [InlineData(Brasilia, "2027-01-01T00:00:00Z", 0)]
    [InlineData(Brasilia, "2027-01-01T01:00:00Z", 0)]
    [InlineData(Brasilia, "2027-01-02T01:00:00Z", 50)]
    [InlineData(Tokyo, "2027-01-02T01:00:00Z", 0)]
    [InlineData(Tokyo, "2027-01-02T22:00:00Z", 0)]
    public async Task A_return_on_the_last_day_of_the_plan_at_22_00_is_on_time(string zone, string returnDate, decimal additional)
    {
        await using var before = HostAt("2026-12-25T00:30:00Z", zone);
        using var renting = before.CreateClient();
        var rental = await RentForSevenDaysAsync(renting);
        await using var host = HostAt("2027-01-02T01:00:00Z", zone);
        using var client = host.CreateClient();

        var simulation = await client.PostAsync($"/api/rentals/{rental.Id}/simulate-return", new { returnDate });
        var returned = await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate });

        Assert.Equal(HttpStatusCode.OK, returned.Status);
        Assert.Equal(0m, returned.Amount("penaltyAmount"));
        Assert.Equal(additional, returned.Amount("additionalAmount"));
        Assert.Equal(additional, simulation.Amount("additionalAmount"));
        var writtenInUtc = returnDate.EndsWith('Z') ? "Z" : "";
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}" + writtenInUtc + "$", simulation.Data.GetProperty("returnDate").GetString());
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T00:00:00$", returned.Data.GetProperty("endDate").GetString());
    }

    [Fact]
    public async Task A_return_date_sent_with_an_offset_is_answered_and_stored_as_the_day_it_is()
    {
        await using var host = HostAt("2026-12-25T00:30:00Z", Brasilia);
        using var client = host.CreateClient();
        var rental = await RentForSevenDaysAsync(client);
        var body = new { returnDate = "2027-01-01T22:00:00-03:00" };

        var simulation = await client.PostAsync($"/api/rentals/{rental.Id}/simulate-return", body);
        var returned = await client.PostAsync($"/api/rentals/{rental.Id}/return", body);

        Assert.Equal("2027-01-01T00:00:00", simulation.Data.GetProperty("returnDate").GetString());
        Assert.Equal("2027-01-01T00:00:00", returned.Data.GetProperty("returnDate").GetString());
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(new DateTime(2027, 1, 1), stored.ReturnDate);
    }

    [Fact]
    public async Task A_birth_date_sent_with_an_offset_and_an_hour_on_the_18th_birthday_is_the_day_and_is_accepted()
    {
        await using var host = HostAt("2026-12-25T13:00:00Z", Brasilia);
        using var client = host.CreateClient();

        var driver = await client.PostAsync("/api/drivers", new
        {
            identifier = "DRV-001", name = "Driver One", cnpj = "12345678000195",
            birthDate = "2008-12-25T10:00:00-03:00", cnhNumber = "12345678901", cnhType = "A"
        });

        driver.AssertCreated();
        Assert.Equal("2008-12-25T00:00:00", driver.Data.GetProperty("birthDate").GetString());
    }
}
