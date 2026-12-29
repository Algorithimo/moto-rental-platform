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
}
