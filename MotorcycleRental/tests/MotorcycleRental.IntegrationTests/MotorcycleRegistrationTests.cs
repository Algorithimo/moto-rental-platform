using System.Net;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

[Collection(ApiCollection.Name)]
public class MotorcycleRegistrationTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_registered_motorcycle_is_stored_can_be_read_back_and_its_event_is_published()
    {
        var created = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23");

        Assert.Equal(HttpStatusCode.OK, created.Status);
        Assert.Equal("ABC1D23", created.Data.GetProperty("plate").GetString());

        var read = await api.Client.ReadAsync($"/api/admin/motorcycles/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, read.Status);
        Assert.Equal("MOTO-001", read.Data.GetProperty("identifier").GetString());
        Assert.Equal(2030, read.Data.GetProperty("year").GetInt32());

        var stored = await api.OnDatabaseAsync(db => db.Motorcycles.AsNoTracking().SingleAsync());
        Assert.Equal(created.Id, stored.Id);
        Assert.Equal("ABC1D23", stored.Plate.Value);

        var published = Assert.IsType<MotorcycleCreatedEvent>(Assert.Single(api.Publisher.Published));
        Assert.Equal(created.Id, published.MotorcycleId);
    }

    [Fact]
    public async Task A_second_motorcycle_with_the_same_plate_is_refused()
    {
        await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-001");

        var second = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-002");

        Assert.Equal(HttpStatusCode.BadRequest, second.Status);
        Assert.Equal(["Plate already exists"], second.Errors);
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
        Assert.Single(api.Publisher.Published);
    }

    [Fact]
    public async Task The_database_itself_refuses_two_motorcycles_with_one_plate()
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => api.OnDatabaseAsync(async db =>
        {
            db.Motorcycles.Add(new Motorcycle("MOTO-001", 2030, "Model A", "ABC1D23", ApiFixture.Today));
            db.Motorcycles.Add(new Motorcycle("MOTO-002", 2030, "Model B", "ABC1D23", ApiFixture.Today));
            await db.SaveChangesAsync();
        }));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }
}
