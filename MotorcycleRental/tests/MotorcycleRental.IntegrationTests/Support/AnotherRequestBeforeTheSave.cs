using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>Does the work of another request, with a connection of its own, just before the first save of the host.</summary>
public sealed class AnotherRequestBeforeTheSave(Func<Task> work) : SaveChangesInterceptor
{
    public bool Played { get; private set; }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!Played)
        {
            Played = true;
            await work();
        }

        return result;
    }
}
