using System.Net;
using System.Text.Json;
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
    public async Task A_registered_motorcycle_is_stored_with_its_event_and_can_be_read_back()
    {
        var created = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23");

        created.AssertCreated();
        var stored = await api.OnDatabaseAsync(db => db.Motorcycles.AsNoTracking().SingleAsync());
        Assert.Equal(created.Id, stored.Id);
        Assert.Equal("ABC1D23", stored.Plate.Value);
        Assert.Equal("Model A", stored.Model);
        Assert.Equal("ABC1D23", created.Data.GetProperty("plate").GetString());
        Assert.Equal("Model A", created.Data.GetProperty("model").GetString());

        var read = await api.Client.ReadAsync($"/api/admin/motorcycles/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, read.Status);
        Assert.Equal("MOTO-001", read.Data.GetProperty("identifier").GetString());
        Assert.Equal(2030, read.Data.GetProperty("year").GetInt32());
        Assert.Equal("Model A", read.Data.GetProperty("model").GetString());

        // No worker runs here: the event waits
        var waiting = await api.OnDatabaseAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync());
        Assert.Equal((nameof(MotorcycleCreatedEvent), 0, (DateTime?)null), (waiting.Type, waiting.Attempts, waiting.SentAt));
        var registered = JsonSerializer.Deserialize<MotorcycleCreatedEvent>(waiting.Payload)!;
        Assert.Equal(waiting.Id, registered.Id);
        Assert.Equal((created.Id, "MOTO-001", 2030, "Model A", "ABC1D23"),
            (registered.MotorcycleId, registered.Identifier, registered.Year, registered.Model, registered.Plate));
    }

    [Fact]
    public async Task A_second_motorcycle_with_the_same_plate_is_refused_and_leaves_no_event()
    {
        await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-001");

        var second = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-002");

        second.AssertRefused("Plate already exists");
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.OutboxMessages.CountAsync()));
    }

    [Fact]
    public async Task Two_motorcycles_may_have_the_same_identifier()
    {
        var first = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-001");
        var second = await api.Client.RegisterMotorcycleAsync(plate: "XYZ9K87", identifier: "MOTO-001");

        first.AssertCreated();
        second.AssertCreated();
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(["MOTO-001", "MOTO-001"], await api.OnDatabaseAsync(db => db.Motorcycles.Select(m => m.Identifier).ToListAsync()));
        Assert.Equal(2, await api.OnDatabaseAsync(db => db.OutboxMessages.CountAsync(m => m.SentAt == null)));
    }

    [Fact]
    public async Task When_the_event_cannot_be_stored_the_motorcycle_is_not_stored_either()
    {
        // The database itself refuses every new row of the outbox while the constraint is there
        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlRawAsync("""ALTER TABLE "OutboxMessages" ADD CONSTRAINT refuse_all CHECK (false) NOT VALID"""));
        Answer answer;
        try
        {
            answer = await api.Client.RegisterMotorcycleAsync();
        }
        finally
        {
            await api.OnDatabaseAsync(db => db.Database.ExecuteSqlRawAsync("""ALTER TABLE "OutboxMessages" DROP CONSTRAINT refuse_all"""));
        }

        Assert.Equal(HttpStatusCode.InternalServerError, answer.Status);
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.OutboxMessages.CountAsync()));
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
