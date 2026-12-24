using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A value that no column can hold is a mistake in the request: the field is told, and the database never sees it
/// (#132, RK-28). Before, the refusal of the database was answered as a failure of the system, 500.
/// </summary>
[Collection(ApiCollection.Name)]
public class ValuesTheDatabaseRefusesTests(ApiFixture api) : IAsyncLifetime
{
    private const string Plate = "Plate must be in format ABC1234 or ABC1D23";

    private static readonly DateTime ExpectedEnd = new(2030, 6, 18);

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static string NotAccepted(string field) => $"{field} has a character that is not accepted: the null character (U+0000)";

    private async Task<Answer> ChangePlateAsync(Guid motorcycleId, string? plate) => await Answer.FromAsync(
        await api.Client.PutAsJsonAsync($"/api/admin/motorcycles/{motorcycleId}/plate", new { plate }, TestContext.Current.CancellationToken));

    [Fact]
    public async Task A_null_character_in_a_text_is_told_by_its_field()
    {
        var motorcycle = await api.Client.PostAsync("/api/admin/motorcycles", new { identifier = "MOTO\0", year = 2030, model = "Model\0", plate = "ABC1D23\0" });
        var driver = await api.Client.PostAsync("/api/drivers",
            new { identifier = "DRV\0", name = "Driver\0One", cnpj = "12345678000195", birthDate = "1990-05-15", cnhNumber = "12345678901", cnhType = "A" });

        motorcycle.AssertInvalid(("identifier", NotAccepted("Identifier")), ("model", NotAccepted("Model")), ("plate", Plate));
        driver.AssertInvalid(("identifier", NotAccepted("Identifier")), ("name", NotAccepted("Name")));
    }

    [Fact]
    public async Task A_null_character_in_the_filter_by_plate_is_told_by_the_name_of_the_filter()
    {
        (await api.Client.ReadAsync("/api/admin/motorcycles?plate=%00")).AssertInvalid("plate", NotAccepted("Plate"));
    }

    [Theory]
    [InlineData("XYZ9876\0", Plate)]
    [InlineData("NOT-A-PLATE", Plate)]
    [InlineData("", "Plate is required")]
    [InlineData(null, "Plate is required")]
    public async Task A_new_plate_that_is_not_one_is_told_the_format_and_the_plate_stays(string? plate, string message)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23");

        (await ChangePlateAsync(motorcycle.Id, plate)).AssertInvalid("plate", message);

        Assert.Equal("ABC1D23", (await api.OnDatabaseAsync(db => db.Motorcycles.AsNoTracking().SingleAsync())).Plate.Value);
    }

    [Fact]
    public async Task A_new_plate_in_small_letters_is_still_accepted()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23");

        Assert.Equal(HttpStatusCode.OK, (await ChangePlateAsync(motorcycle.Id, " xyz9876 ")).Status);
    }

    [Theory]
    [InlineData("return")]
    [InlineData("simulate-return")]
    public async Task A_return_so_late_that_its_amount_does_not_fit_is_told_by_its_date_and_the_day_before_is_accepted(string action)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        var rental = await api.Client.RentAsync(driver.Id, motorcycle.Id, "Days7");
        // 210 of the plan and 50 for each day after its end
        var lastDay = ExpectedEnd.AddDays((double)decimal.Floor((Rental.LargestAmount - 210m) / 50m));
        Task<Answer> On(DateTime day) => api.Client.PostAsync($"/api/rentals/{rental.Id}/{action}", new { returnDate = day.ToString("yyyy-MM-dd") });

        (await On(lastDay.AddDays(1))).AssertInvalid("returnDate", "Return date is too far in the future");
        (await On(new DateTime(9999, 12, 31))).AssertInvalid("returnDate", "Return date is too far in the future");
        Assert.Equal(HttpStatusCode.OK, (await On(lastDay)).Status);
    }

    [Fact]
    public async Task The_largest_amount_of_the_domain_is_the_one_the_columns_hold()
    {
        var rental = await api.OnDatabaseAsync(db => Task.FromResult(db.Model.FindEntityType(typeof(Rental))!));

        foreach (var amount in new[] { nameof(Rental.FinalAmount), nameof(Rental.AdditionalAmount), nameof(Rental.PenaltyAmount) })
        {
            var column = rental.FindProperty(amount)!;
            Assert.Equal(Rental.LargestAmount, (decimal)Math.Pow(10, column.GetPrecision()!.Value - column.GetScale()!.Value) - 0.01m);
        }
    }

    [Fact]
    public async Task A_text_as_long_as_its_column_is_stored_and_one_character_more_is_told_by_its_field()
    {
        object Motorcycle(int more) => new { identifier = new string('i', 50 + more), year = 2030, model = new string('m', 100 + more), plate = "ABC1D23" };
        object Driver(int more) => new
        {
            identifier = new string('i', 50 + more), name = new string('n', 200 + more), cnpj = "12345678000195",
            birthDate = "1990-05-15", cnhNumber = "12345678901", cnhType = "A"
        };

        (await api.Client.PostAsync("/api/admin/motorcycles", Motorcycle(1))).AssertInvalid(
            ("identifier", "Identifier must not exceed 50 characters"), ("model", "Model must not exceed 100 characters"));
        (await api.Client.PostAsync("/api/drivers", Driver(1))).AssertInvalid(
            ("identifier", "Identifier must not exceed 50 characters"), ("name", "Name must not exceed 200 characters"));
        (await api.Client.PostAsync("/api/admin/motorcycles", Motorcycle(0))).AssertCreated();
        (await api.Client.PostAsync("/api/drivers", Driver(0))).AssertCreated();
    }
}
