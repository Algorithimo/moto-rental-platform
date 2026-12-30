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
        var driver = await api.Client.SignUpWithPhotoAsync();
        (await api.Client.RentAsync(rented.Id)).AssertCreated();

        var answer = await ChangePlateAsync(rented.Id, "  abc1d23  ");

        answer.AssertRefused("Plate already exists");
    }

    [Theory]
    [InlineData("ABC1D23")]
    [InlineData("  abc1d23  ")]
    public async Task The_own_plate_of_a_motorcycle_is_refused_with_spaces_as_without_them(string sent)
    {
        var created = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23");

        (await ChangePlateAsync(created.Id, sent)).AssertRefused("Plate already exists");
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

    [Fact]
    public async Task A_plate_is_changed_in_any_case_and_with_spaces()
    {
        var created = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23");

        var changed = await ChangePlateAsync(created.Id, "  xyz9k87  ");

        Assert.Equal("XYZ9K87", changed.Data.GetProperty("plate").GetString());
        var read = (await api.Client.ReadAsync($"/api/admin/motorcycles/{created.Id}")).Data;
        Assert.Equal(("MOTO-001", 2030, "Model A", "XYZ9K87"), (read.GetProperty("identifier").GetString(), read.GetProperty("year").GetInt32(),
            read.GetProperty("model").GetString(), read.GetProperty("plate").GetString()));
        Assert.Equal("XYZ9K87", (await api.OnDatabaseAsync(db => db.Motorcycles.AsNoTracking().SingleAsync())).Plate.Value);
    }

    [Theory]
    [InlineData("abc1d23")]
    [InlineData("  abc1d23  ")]
    public async Task A_repeated_plate_is_refused_however_it_is_written(string sent)
    {
        await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-001");
        var other = await api.Client.RegisterMotorcycleAsync(plate: "XYZ9K87", identifier: "MOTO-002");

        (await api.Client.RegisterMotorcycleAsync(plate: sent, identifier: "MOTO-003")).AssertRefused("Plate already exists");
        (await ChangePlateAsync(other.Id, sent)).AssertRefused("Plate already exists");

        var plates = await api.OnDatabaseAsync(db => db.Motorcycles.AsNoTracking().Select(m => m.Plate.Value).OrderBy(p => p).ToListAsync());
        Assert.Equal(["ABC1D23", "XYZ9K87"], plates);
        Assert.Equal(2, await api.OnDatabaseAsync(db => db.OutboxMessages.CountAsync()));
    }

    [Theory]
    [InlineData("ABC-1234", "Plate must be in format ABC1234 or ABC1D23")]
    [InlineData("AB1234", "Plate must be in format ABC1234 or ABC1D23")]
    [InlineData("", "Plate is required")]
    [InlineData(null, "Plate is required")]
    public async Task A_plate_out_of_the_formats_is_refused_on_both_paths(string? sent, string sentence)
    {
        var created = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23");

        // Without the field when nothing is sent, and not with a null in it
        object body = sent is null ? new { } : new { plate = sent };
        object registration = sent is null
            ? new { identifier = "MOTO-002", year = 2030, model = "Model A" }
            : new { identifier = "MOTO-002", year = 2030, model = "Model A", plate = sent };

        (await api.Client.PostAsync("/api/admin/motorcycles", registration)).AssertInvalid("plate", sentence);
        var change = await api.Client.PutAsJsonAsync($"/api/admin/motorcycles/{created.Id}/plate", body, TestContext.Current.CancellationToken);
        (await Answer.FromAsync(change)).AssertInvalid("plate", sentence);
        Assert.Equal("ABC1D23", (await api.OnDatabaseAsync(db => db.Motorcycles.AsNoTracking().SingleAsync())).Plate.Value);
    }
}
