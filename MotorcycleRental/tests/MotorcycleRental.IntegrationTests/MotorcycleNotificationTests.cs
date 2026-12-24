using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// Step 2 of the happy path through a real broker: the API publishes, RabbitMQ routes, the consumer stores.
/// </summary>
[Collection(ApiWithBrokerCollection.Name)]
public class MotorcycleNotificationTests(ApiWithBrokerFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await api.ResetAsync();
        await api.ConsumerIsListeningAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task<int> NotificationsAsync() => api.OnDatabaseAsync(db => db.MotorcycleEvents.CountAsync());

    [Fact]
    public async Task A_motorcycle_of_the_cutoff_year_produces_one_stored_notification()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", year: 2024);

        await Eventually.TrueAsync(async () => await NotificationsAsync() >= 1, "a notification stored for the motorcycle of 2024");

        var stored = await api.OnDatabaseAsync(db => db.MotorcycleEvents.AsNoTracking().SingleAsync());
        Assert.Equal(motorcycle.Id, stored.MotorcycleId);
        Assert.Equal(2024, stored.Year);
    }

    [Fact]
    public async Task A_motorcycle_of_another_year_produces_none()
    {
        var other = await api.Client.RegisterMotorcycleAsync(plate: "XYZ9876", identifier: "MOTO-2023", year: 2023);
        // The consumer handles one message at a time, in order: when the notification of this second motorcycle
        // is stored, the message of the first has already been handled.
        var sentinel = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-2024", year: 2024);

        await Eventually.TrueAsync(async () => await NotificationsAsync() >= 1, "the notification of the motorcycle sent after");

        var stored = await api.OnDatabaseAsync(db => db.MotorcycleEvents.AsNoTracking().ToListAsync());
        Assert.Equal([sentinel.Id], stored.Select(e => e.MotorcycleId));
        Assert.DoesNotContain(stored, e => e.MotorcycleId == other.Id);
    }

    [Fact]
    public async Task The_same_event_delivered_twice_stores_one_notification()
    {
        var delivered = new MotorcycleRental.Domain.Events.MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-TWICE", 2024, "Model A", "TWC1E23");

        await api.PublishAsync(delivered);
        await api.PublishAsync(delivered);
        // Handled after the two deliveries above: when its notification is stored, both were handled.
        var sentinel = await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-AFTER", year: 2024);

        await Eventually.TrueAsync(
            async () => await api.OnDatabaseAsync(db => db.MotorcycleEvents.AnyAsync(e => e.MotorcycleId == sentinel.Id)),
            "the notification of the motorcycle sent after");

        var stored = await api.OnDatabaseAsync(db => db.MotorcycleEvents.AsNoTracking().ToListAsync());
        Assert.Single(stored, e => e.MotorcycleId == delivered.MotorcycleId);
        Assert.Equal(2, stored.Count);
    }

    [Fact]
    public async Task An_event_that_no_queue_receives_is_not_taken_as_published()
    {
        var registered = new MotorcycleRental.Domain.Events.MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-LOST", 2024, "Model A", "LST1A23");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => api.PublishAsync(registered, routingKey: "no.queue.is.bound.to.this"));

        Assert.Contains("no.queue.is.bound.to.this", error.Message);
    }
}
