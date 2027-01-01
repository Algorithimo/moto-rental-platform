using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Infrastructure.Services;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>
/// Which failures can pass on a second attempt: a connection that dropped or an answer that did not arrive in time.
/// A refusal and an error of the program fail the same way every time.
/// </summary>
public class TransientFailuresTests
{
    private static readonly ShutdownEventArgs ConnectionLost = new(ShutdownInitiator.Library, 541, "Connection lost");

    public static TheoryData<string, Exception> Passing => new()
    {
        { "an answer that did not arrive in time", new TimeoutException("No answer in time") },
        { "an error of the database driver that says it is transient", new NpgsqlException("Dropped", new TimeoutException()) },
        { "the same, wrapped by the save of the object mapper", new DbUpdateException("Save failed", new NpgsqlException("Dropped", new IOException())) },
        { "the same, wrapped as an invalid operation", new InvalidOperationException("Failed", new NpgsqlException("Dropped", new SocketException())) },
        { "a session ended by the restart of the database", new PostgresException("terminating connection due to administrator command", "FATAL", "FATAL", "57P01") },
        { "a broker that cannot be reached", new BrokerUnreachableException(new IOException("Refused")) },
        { "a channel to the broker that was closed", new AlreadyClosedException(ConnectionLost) },
        { "an operation of the broker interrupted", new OperationInterruptedException(ConnectionLost) },
        { "a stream that broke", new IOException("Broken pipe") },
        { "a socket that failed", new SocketException((int)SocketError.ConnectionReset) },
    };

    public static TheoryData<string, Exception> Lasting => new()
    {
        { "a refusal of a business rule", new BusinessRuleException("PLATE_EXISTS", "Plate already exists") },
        { "a refusal of the domain", new InvalidDomainOperationException("Cannot update plate while motorcycle has active rentals") },
        { "a record changed by another request", new ConcurrencyConflictException("The record was changed by another request") },
        { "a value nobody can use", new ArgumentException("Bad value") },
#pragma warning disable CA2201 // the test is about an exception of the runtime
        { "an error of the program", new NullReferenceException() },
#pragma warning restore CA2201
        { "an error of the database driver that is not transient", new NpgsqlException("Bad command") },
        { "a save refused by the database", new DbUpdateException("Save failed", new NpgsqlException("Bad command")) },
    };

    [Theory]
    [MemberData(nameof(Passing))]
    public void A_failure_that_can_pass_is_transient(string failure, Exception error)
    {
        Assert.True(TransientFailures.IsTransient(error), failure);
    }

    [Theory]
    [MemberData(nameof(Lasting))]
    public void A_failure_that_fails_the_same_way_every_time_is_not_transient(string failure, Exception error)
    {
        Assert.False(TransientFailures.IsTransient(error), failure);
    }
}
