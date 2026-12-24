using System.Net.Sockets;
using MotorcycleRental.Domain.Exceptions;
using Npgsql;
using RabbitMQ.Client.Exceptions;

namespace MotorcycleRental.Infrastructure.Services
{
    /// <summary>
    /// Tells a failure that can pass on a second attempt (a connection that dropped, an answer that did not arrive in
    /// time) from one that fails the same way every time (a refusal of a rule, an error of the program). It knows the
    /// errors of the database driver and of the broker client, so it lives here and not in the application.
    /// </summary>
    public static class TransientFailures
    {
        public static bool IsTransient(Exception error)
        {
            // The object mapper and the drivers wrap the failure of the connection; the cause is further in.
            for (var current = error; current is not null; current = current.InnerException)
            {
                switch (current)
                {
                    case DomainException:
                        return false;
                    case NpgsqlException database:
                        return database.IsTransient;
                    case TimeoutException:
                    case BrokerUnreachableException:
                    case OperationInterruptedException: // AlreadyClosedException is one of these
                    case IOException:
                    case SocketException:
                        return true;
                }
            }

            return false;
        }
    }
}
