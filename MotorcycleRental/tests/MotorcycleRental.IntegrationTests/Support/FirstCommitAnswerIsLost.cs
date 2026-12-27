using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// Lets the first commit be done by the database and then fails as a connection that dropped before the answer, so the
/// retry finds the work already done.
/// </summary>
public sealed class FirstCommitAnswerIsLost : DbTransactionInterceptor
{
    public bool Lost { get; private set; }

    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (Lost) return Task.CompletedTask;

        Lost = true;
        throw new NpgsqlException("The connection was dropped", new TimeoutException("No answer in time"));
    }
}
