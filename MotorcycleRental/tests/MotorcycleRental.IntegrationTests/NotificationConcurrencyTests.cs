using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The same event handled by many at the same moment, against the real database.</summary>
[Collection(ApiCollection.Name)]
public class NotificationConcurrencyTests(ApiFixture api) : IAsyncLifetime
{
    private const int Deliveries = 12;

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task One_event_handled_many_times_at_the_same_moment_is_stored_exactly_once()
    {
        var registered = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-RACE", 2024, "Model A", "RCE1A23");
        var start = new TaskCompletionSource();

        var handling = Enumerable.Range(0, Deliveries).Select(_ => Task.Run(async () =>
        {
            await using var scope = api.OnHost(services => services.CreateAsyncScope());
            var handler = scope.ServiceProvider.GetRequiredService<IMotorcycleCreatedHandler>();
            await start.Task;
            return await handler.HandleAsync(registered);
        })).ToList();
        start.SetResult();
        var outcomes = await Task.WhenAll(handling);

        Assert.Equal(1, outcomes.Count(o => o == NotificationOutcome.Stored));
        Assert.Equal(Deliveries - 1, outcomes.Count(o => o == NotificationOutcome.AlreadyHandled));
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.MotorcycleEvents.CountAsync()));
    }
}
