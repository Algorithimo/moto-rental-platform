using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The line of waiting events against the real database: its order, and who may take from it.</summary>
[Collection(ApiCollection.Name)]
public class OutboxTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static OutboxMessage Waiting(int number) => new(Guid.NewGuid(), "Test", $$"""{"number":{{number}}}""", DateTime.UtcNow);

    private async Task<List<Guid>> StoreWaitingAsync(int count)
    {
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
        {
            var message = Waiting(i);
            await api.OnDatabaseAsync(async db => { db.OutboxMessages.Add(message); await db.SaveChangesAsync(); });
            ids.Add(message.Id);
        }
        return ids;
    }

    private async Task<bool> WithPendingAsync(int max, Func<IReadOnlyList<OutboxMessage>, Task> work)
    {
        await using var scope = api.OnHost(services => services.CreateAsyncScope());
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Outbox.WithPendingAsync(max, work);
    }

    private Task<int> WaitingAsync() => api.OnDatabaseAsync(db => db.OutboxMessages.CountAsync(m => m.SentAt == null));

    [Fact]
    public async Task The_waiting_events_are_handed_over_oldest_first_and_what_changed_in_them_is_stored()
    {
        var ids = await StoreWaitingAsync(5);

        var first = new List<Guid>();
        await WithPendingAsync(3, pending =>
        {
            first.AddRange(pending.Select(m => m.Id));
            pending[0].MarkAsSent(DateTime.UtcNow);
            pending[1].MarkAsFailed("Something: went wrong");
            return Task.CompletedTask;
        });
        var second = new List<Guid>();
        await WithPendingAsync(10, pending => { second.AddRange(pending.Select(m => m.Id)); return Task.CompletedTask; });

        Assert.Equal(ids.Take(3), first);
        Assert.Equal(ids.Skip(1), second);
        var failed = await api.OnDatabaseAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == ids[1]));
        Assert.Equal((1, "Something: went wrong", (DateTime?)null), (failed.Attempts, failed.LastError, failed.SentAt));
    }

    [Fact]
    public async Task While_one_caller_works_another_gets_nothing_and_does_not_wait()
    {
        await StoreWaitingAsync(2);
        bool? secondWorked = null;

        var firstWorked = await WithPendingAsync(1, async _ =>
            secondWorked = await WithPendingAsync(1, _ => throw new InvalidOperationException("The second caller was given events")));

        Assert.True(firstWorked);
        Assert.False(secondWorked);
        Assert.Equal(2, await WaitingAsync());
    }

    [Fact]
    public async Task When_the_work_fails_nothing_of_it_is_stored_and_the_next_caller_may_work()
    {
        await StoreWaitingAsync(1);

        await Assert.ThrowsAsync<TimeoutException>(() => WithPendingAsync(1, pending =>
        {
            pending[0].MarkAsSent(DateTime.UtcNow);
            throw new TimeoutException();
        }));

        Assert.Equal(1, await WaitingAsync());
        Assert.True(await WithPendingAsync(1, _ => Task.CompletedTask));
    }
}
