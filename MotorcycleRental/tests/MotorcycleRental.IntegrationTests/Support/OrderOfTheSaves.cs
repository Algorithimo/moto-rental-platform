using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// When a change of plate began its commit and when the insert of a rental ended, as the database made them wait. The
/// lock of the change lasts until its commit and the foreign key of the rental waits for it, so a plate that changed
/// before the motorcycle was rented began its commit before the insert ended. The other way round, the rental existed.
/// </summary>
public sealed class OrderOfTheSaves
{
    private readonly ConcurrentDictionary<Guid, bool> _changing = [];

    public OrderOfTheSaves() => Interceptors = [new Commands(this), new Commits(this)];

    public IInterceptor[] Interceptors { get; }

    public long? ChangeBeganItsCommit { get; private set; }

    public long? RentalWasInserted { get; private set; }

    public void Clear() => (ChangeBeganItsCommit, RentalWasInserted) = (null, null);

    private sealed class Commands(OrderOfTheSaves order) : DbCommandInterceptor
    {
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO \"Rentals\"", StringComparison.Ordinal)) order.RentalWasInserted = Stopwatch.GetTimestamp();
            if (command.CommandText.Contains("UPDATE \"Motorcycles\"", StringComparison.Ordinal)) order._changing[eventData.Context!.ContextId.InstanceId] = true;
            return ValueTask.FromResult(result);
        }
    }

    private sealed class Commits(OrderOfTheSaves order) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (order._changing.TryRemove(eventData.Context!.ContextId.InstanceId, out _)) order.ChangeBeganItsCommit = Stopwatch.GetTimestamp();
            return ValueTask.FromResult(result);
        }
    }
}
