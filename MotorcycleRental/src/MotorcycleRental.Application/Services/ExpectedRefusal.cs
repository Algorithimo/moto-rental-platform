using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.Application.Services
{
    /// <summary>
    /// A refusal an operation expects, and the one place that turns it into an answer and logs it. What is not in the
    /// list of an operation is not caught: it leaves the service and is answered 500.
    /// </summary>
    public sealed class ExpectedRefusal
    {
        private readonly Type _type;
        private readonly string _entry;

        private ExpectedRefusal(Type type, string entry) =>
            (_type, _entry) = (type, entry);

        /// <summary>A rule that refuses: its message is the answer, and the log does not keep the exception.</summary>
        public static ExpectedRefusal Rule<TException>(string entry = "Business rule violation: {Reason}") where TException : DomainException =>
            new(typeof(TException), entry);

        /// <summary>Runs the use case and answers the refusals of the list, logged with the logger of the service.</summary>
        public static async Task<ApiResponse<T>> HandledAsync<T>(ILogger logger, ExpectedRefusal[] expected, Func<Task<ApiResponse<T>>> useCase)
        {
            try
            {
                return await useCase();
            }
            catch (DomainException ex) when (Array.Find(expected, e => e._type.IsInstanceOfType(ex)) is { } refusal)
            {
                logger.LogWarning(refusal._entry, ex.Message);
                return ApiResponse<T>.Refusal(ex.Message);
            }
        }
    }
}
