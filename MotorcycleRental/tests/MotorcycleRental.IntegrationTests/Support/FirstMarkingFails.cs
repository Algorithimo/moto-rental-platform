using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// Once asked, fails the next command that changes a row of the outbox, as a worker that died between sending an event
/// and marking it. Every later command runs.
/// </summary>
internal sealed class FirstMarkingFails : DbCommandInterceptor
{
    private int _armed;

    public bool Armed => Volatile.Read(ref _armed) == 1;

    public void Arm() => Volatile.Write(ref _armed, 1);

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("UPDATE \"OutboxMessages\"", StringComparison.Ordinal)
            && Interlocked.CompareExchange(ref _armed, 0, 1) == 1)
        {
            throw new NpgsqlException("The connection was dropped");
        }

        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
