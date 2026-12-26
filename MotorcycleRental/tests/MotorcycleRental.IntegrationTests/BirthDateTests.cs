using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A birth date is a day of the calendar. The clock of the suite says 10 June 2030, so whoever was born on
/// 10 June 2012 turns 18 on that day.
/// </summary>
[Collection(ApiCollection.Name)]
public class BirthDateTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task<Answer> SignUpBornOnAsync(string birthDate) => api.Client.PostAsync("/api/drivers", new
    {
        identifier = "DRV-001", name = "Driver One", cnpj = "12345678000195",
        birthDate, cnhNumber = "12345678901", cnhType = "A"
    });

    [Theory]
    [InlineData("2012-06-10")]
    [InlineData("2012-06-10T00:00:00")]
    [InlineData("2012-06-10T10:00:00")]
    [InlineData("2012-06-10T23:59:59")]
    [InlineData("2012-06-10T10:00:00Z")]
    public async Task On_the_18th_birthday_a_birth_date_sent_in_each_form_is_accepted_stored_and_answered_as_the_day(string sent)
    {
        var created = await SignUpBornOnAsync(sent);

        created.AssertCreated();
        Assert.Equal("2012-06-10T00:00:00", created.Data.GetProperty("birthDate").GetString());
        var read = await api.Client.ReadAsync($"/api/drivers/{created.Id}");
        Assert.Equal("2012-06-10T00:00:00", read.Data.GetProperty("birthDate").GetString());
        var stored = await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync());
        Assert.Equal(new DateTime(2012, 6, 10), stored.BirthDate);
    }
}
