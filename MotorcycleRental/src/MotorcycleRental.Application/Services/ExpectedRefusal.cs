using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.Application.Services
{
    /// <summary>
    /// A refusal an operation expects, and the one place that turns it into an answer and logs it. What is not in the
    /// list of an operation is not caught: it leaves the service, and the error middleware answers it by its type.
    /// </summary>
    public sealed class ExpectedRefusal
    {
        private readonly Type _type;
        private readonly string _entry;
        private readonly bool _keepsException;
        private readonly string? _sentence;
        private readonly bool _notFound;

        private ExpectedRefusal(Type type, string entry, bool keepsException, string? sentence = null, bool notFound = false) =>
            (_type, _entry, _keepsException, _sentence, _notFound) = (type, entry, keepsException, sentence, notFound);

        /// <summary>A rule that refuses: its message is the answer, and the log does not keep the exception.</summary>
        public static ExpectedRefusal Rule<TException>(string entry = "Business rule violation: {Reason}") where TException : DomainException =>
            new(typeof(TException), entry, keepsException: false);

        /// <summary>A rule that only the database found, where the check before should have: the log keeps the exception.</summary>
        public static ExpectedRefusal LastGuard(string entry) => new(typeof(BusinessRuleException), entry, keepsException: true);

        /// <summary>Another request got there first: the answer is the sentence of the operation.</summary>
        public static ExpectedRefusal Conflict(string sentence, string entry = "Conflict with another request") =>
            new(typeof(ConcurrencyConflictException), entry, keepsException: true, sentence);

        /// <summary>A record the operation needs was deleted while it ran.</summary>
        public static ExpectedRefusal DeletedMeanwhile(string entry) =>
            new(typeof(EntityNotFoundException), entry, keepsException: true, notFound: true);

        /// <summary>Runs the use case and answers the refusals of the list, logged with the logger of the service.</summary>
        public static async Task<ApiResponse<T>> HandledAsync<T>(ILogger logger, ExpectedRefusal[] expected, Func<Task<ApiResponse<T>>> useCase)
        {
            try
            {
                return await useCase();
            }
            catch (DomainException ex) when (Array.Find(expected, e => e._type.IsInstanceOfType(ex)) is { } refusal)
            {
#pragma warning disable CA2254 // each expected refusal brings its own text of the log
                if (refusal._keepsException)
                {
                    logger.LogWarning(ex, refusal._entry);
                }
                else
                {
                    logger.LogWarning(refusal._entry, ex.Message);
                }
#pragma warning restore CA2254

                return refusal._notFound
                    ? ApiResponse<T>.NotFound(ex.Message)
                    : ApiResponse<T>.Refusal(refusal._sentence ?? ex.Message);
            }
        }
    }
}
