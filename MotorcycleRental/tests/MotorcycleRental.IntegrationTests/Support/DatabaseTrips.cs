using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The round trips to the database, in order, seen from the object mapper: each command, commit and savepoint is one.
/// The start of a transaction is not: the driver keeps it and sends it together with the next command. That the count is
/// the one of the network was checked with a proxy (docs/milestone-1/192-rental-creation-time/evidence).
/// </summary>
public sealed partial class DatabaseTrips
{
    private readonly List<string> _trips = [];
    private readonly List<string> _statements = [];

    public DatabaseTrips() => Interceptors = [new Commands(this), new Transactions(this)];

    public IInterceptor[] Interceptors { get; }

    /// <summary>What was sent since the last time this was asked.</summary>
    public IReadOnlyList<string> Take()
    {
        lock (_trips)
        {
            var taken = _trips.ToList();
            _trips.Clear();
            return taken;
        }
    }

    /// <summary>The text of each command sent since the host started, for a test about what a statement asks.</summary>
    public IReadOnlyList<string> Statements
    {
        get { lock (_trips) return _statements.ToList(); }
    }

    private void Add(DbCommand command)
    {
        lock (_trips) _statements.Add(command.CommandText);
        Add(Describe(command.CommandText));
    }

    private void Add(string trip)
    {
        lock (_trips) _trips.Add(trip);
    }

    /// <summary>"SELECT Drivers, Rentals": the verb and the tables, so that a change of columns is not a new trip.</summary>
    private static string Describe(string sql)
    {
        var tables = Tables().Matches(sql).Select(m => m.Groups[1].Value).Distinct();
        var verb = sql.Contains("FOR UPDATE", StringComparison.Ordinal) ? "LOCK" : Verb().Match(sql).Value;
        return $"{verb} {string.Join(", ", tables)}";
    }

    [GeneratedRegex("(?:FROM|JOIN|INTO|UPDATE)\\s+\"(\\w+)\"")]
    private static partial Regex Tables();

    [GeneratedRegex("\\w+")]
    private static partial Regex Verb();

    private sealed class Commands(DatabaseTrips trips) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            trips.Add(command);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            trips.Add(command);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<object> result, CancellationToken cancellationToken = default)
        {
            trips.Add(command);
            return ValueTask.FromResult(result);
        }
    }

    private sealed class Transactions(DatabaseTrips trips) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default) => Add("COMMIT", result);

        public override ValueTask<InterceptionResult> TransactionRollingBackAsync(DbTransaction transaction, TransactionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default) => Add("ROLLBACK", result);

        public override ValueTask<InterceptionResult> CreatingSavepointAsync(DbTransaction transaction, TransactionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default) => Add("SAVEPOINT", result);

        public override ValueTask<InterceptionResult> ReleasingSavepointAsync(DbTransaction transaction, TransactionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default) => Add("RELEASE SAVEPOINT", result);

        private ValueTask<InterceptionResult> Add(string trip, InterceptionResult result)
        {
            trips.Add(trip);
            return ValueTask.FromResult(result);
        }
    }
}
