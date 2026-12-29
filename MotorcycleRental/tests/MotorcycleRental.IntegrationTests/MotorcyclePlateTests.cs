using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

[Collection(ApiCollection.Name)]
public class MotorcyclePlateTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("abc1d23")]
    [InlineData("  abc1d23  ")]
    [InlineData("  ABC1D23  ")]
    public async Task A_plate_in_small_letters_or_with_spaces_is_registered_and_kept_in_capitals(string sent)
    {
        var created = await api.Client.RegisterMotorcycleAsync(plate: sent);

        created.AssertCreated();
        Assert.Equal("ABC1D23", created.Data.GetProperty("plate").GetString());
        var read = await api.Client.ReadAsync($"/api/admin/motorcycles/{created.Id}");
        Assert.Equal("ABC1D23", read.Data.GetProperty("plate").GetString());
        var list = await api.Client.ReadAsync("/api/admin/motorcycles");
        Assert.Equal("ABC1D23", list.Data.GetProperty("items")[0].GetProperty("plate").GetString());
        var stored = await api.OnDatabaseAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync());
        Assert.Equal("ABC1D23", JsonSerializer.Deserialize<MotorcycleCreatedEvent>(stored.Payload)!.Plate);
    }

    [Fact]
    public async Task A_plate_of_another_motorcycle_with_spaces_is_refused_as_without_them_also_on_a_rented_one()
    {
        await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-001");
        var rented = await api.Client.RegisterMotorcycleAsync(plate: "XYZ9K87", identifier: "MOTO-002");
        var driver = await api.Client.SignUpDriverAsync();
        (await api.Client.RentAsync(driver.Id, rented.Id)).AssertCreated();

        var answer = await ChangePlateAsync(rented.Id, "  abc1d23  ");

        answer.AssertRefused("Plate already exists");
    }

    private async Task<Answer> ChangePlateAsync(Guid id, string? plate) => await Answer.FromAsync(
        await api.Client.PutAsJsonAsync($"/api/admin/motorcycles/{id}/plate", new { plate }, TestContext.Current.CancellationToken));

    [Fact]
    public async Task The_plate_is_described_in_the_same_way_in_both_requests()
    {
        var document = await PublishedDocument.ReadAsync(api);
        string DescriptionIn(string schema) => PublishedDocument.TextOf(
            document.Schemas.Single(s => s.Name == schema).Json.GetProperty("properties").GetProperty("plate"), "description");

        var registration = DescriptionIn("CreateMotorcycleRequest");

        Assert.Equal(registration, DescriptionIn("UpdateMotorcyclePlateRequest"));
        foreach (var words in new[] { "ABC1234 or ABC1D23", "in any case", "spaces around it", "kept in capital letters" })
            Assert.Contains(words, registration);
    }
}
