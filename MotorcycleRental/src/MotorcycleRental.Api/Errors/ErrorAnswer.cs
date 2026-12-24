using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.Api.Errors
{
    /// <summary>
    /// Every answer of the API that is not a success (ADR 0007): the only class that chooses its status and writes its
    /// shape, problem details (RFC 9457). What is wrong in a field of the request goes to "errors", by the name the
    /// request gives the field; what is not about a field goes to "detail".
    /// </summary>
    public sealed class ErrorAnswer : IStatusCodeActionResult
    {
        private const string MediaType = "application/problem+json";

        private readonly int _status;
        private readonly IReadOnlyList<FieldError> _fieldErrors;

        private ErrorAnswer(int status, string? detail, IReadOnlyList<FieldError> fieldErrors)
        {
            _status = status;
            Detail = detail;
            _fieldErrors = fieldErrors;
        }

        public int? StatusCode => _status;

        public string? Detail { get; }

        public static ErrorAnswer Of(int status, string detail) => new(status, detail, []);

        /// <summary>A result of the application, by its kind and never by its words.</summary>
        public static ErrorAnswer From<T>(ApiResponse<T> response) => response.Kind switch
        {
            ErrorKind.Validation => new(StatusCodes.Status400BadRequest, null, response.FieldErrors),
            ErrorKind.NotFound => Of(StatusCodes.Status404NotFound, response.Errors[0]),
            ErrorKind.Refusal => Of(StatusCodes.Status409Conflict, response.Errors[0]),
            _ => Of(StatusCodes.Status500InternalServerError, response.Errors[0])
        };

        /// <summary>An exception that nobody handled. The text of one that nobody foresaw is shown only when asked.</summary>
        public static ErrorAnswer From(Exception exception, bool showMessage) => exception switch
        {
            BusinessRuleException or InvalidDomainOperationException => Of(StatusCodes.Status409Conflict, exception.Message),
            EntityNotFoundException => Of(StatusCodes.Status404NotFound, exception.Message),
            BadHttpRequestException unreadable => Of(unreadable.StatusCode, "The request could not be read"),
            _ => Of(StatusCodes.Status500InternalServerError,
                showMessage ? exception.Message : "An error occurred while processing your request")
        };

        /// <summary>A status that the framework chose before any code of the API ran, and answered with no body.</summary>
        public static ErrorAnswer From(int status) => Of(status, status switch
        {
            StatusCodes.Status404NotFound => "There is nothing at this address",
            StatusCodes.Status405MethodNotAllowed => "This address does not accept this method",
            StatusCodes.Status415UnsupportedMediaType => "This type of content is not accepted: send application/json, or multipart/form-data for a file",
            _ => "The request was refused"
        });

        public Task ExecuteResultAsync(ActionContext context) => WriteAsync(context.HttpContext);

        public Task WriteAsync(HttpContext context)
        {
            var problem = new ProblemDetails
            {
                Title = ReasonPhrases.GetReasonPhrase(_status),
                Status = _status,
                Detail = Detail
            };

            if (_fieldErrors.Count > 0)
            {
                problem.Extensions["errors"] = _fieldErrors
                    .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.Field), e => e.Message)
                    .ToDictionary(field => field.Key, field => field.ToArray());
            }

            problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;

            context.Response.StatusCode = _status;
            return context.Response.WriteAsJsonAsync(problem, options: null, contentType: MediaType);
        }
    }
}
