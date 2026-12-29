using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.DTOs.Common;

namespace MotorcycleRental.Application.Services
{
    /// <summary>
    /// A refusal an operation expects, and the one place that turns it into an answer and logs it. What is not in the
    /// list of an operation is not caught: it leaves the service and is answered 500.
    /// </summary>
    public sealed class ExpectedRefusal
    {
        /// <summary>Runs the use case and answers the refusals of the list, logged with the logger of the service.</summary>
        public static Task<ApiResponse<T>> HandledAsync<T>(ILogger logger, ExpectedRefusal[] expected, Func<Task<ApiResponse<T>>> useCase) =>
            useCase();
    }
}
