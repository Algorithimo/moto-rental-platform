using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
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
            var registered = (TimeProvider)services.Single(s => s.ServiceType == typeof(TimeProvider)).ImplementationInstance!;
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
}
