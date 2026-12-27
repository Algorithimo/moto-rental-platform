using System.Text.Json.Serialization;

namespace MotorcycleRental.Application.DTOs.Common
{
    /// <summary>What every success of the API answers with: the result is in "data".</summary>
    public record ApiResponse<T>
    {
        /// <summary>True in every success. A refusal has another shape, problem details.</summary>
        public bool Success { get; init; }

        /// <summary>The result of the operation.</summary>
        public T? Data { get; init; }

        /// <summary>A sentence about what was done; null when there is nothing to say.</summary>
        public string? Message { get; init; }

        /// <summary>Empty in a success.</summary>
        public List<string> Errors { get; init; } = new();

        /// <summary>For the code that answers the request; it is not part of the answer.</summary>
        [JsonIgnore]
        public ErrorKind Kind { get; private init; }

        /// <summary>For a request that is not valid, what is wrong with each field; it is not part of the answer.</summary>
        [JsonIgnore]
        public IReadOnlyList<FieldError> FieldErrors { get; private init; } = [];

        public static ApiResponse<T> SuccessResponse(T data, string? message = null)
        {
            return new ApiResponse<T>
            {
                Success = true,
                Data = data,
                Message = message
            };
        }

        public static ApiResponse<T> ValidationFailure(params IReadOnlyList<FieldError> errors) =>
            Error(ErrorKind.Validation, [.. errors.Select(e => e.Message)]) with { FieldErrors = errors };

        public static ApiResponse<T> NotFound(string error) => Error(ErrorKind.NotFound, [error]);

        public static ApiResponse<T> Refusal(string error) => Error(ErrorKind.Refusal, [error]);

        public static ApiResponse<T> Failure(string error) => Error(ErrorKind.Failure, [error]);

        private static ApiResponse<T> Error(ErrorKind kind, List<string> errors)
        {
            return new ApiResponse<T>
            {
                Success = false,
                Kind = kind,
                Errors = errors
            };
        }
    }
}