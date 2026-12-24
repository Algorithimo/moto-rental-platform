using System.Text.Json.Serialization;

namespace MotorcycleRental.Application.DTOs.Common
{
    public record ApiResponse<T>
    {
        public bool Success { get; init; }
        public T? Data { get; init; }
        public string? Message { get; init; }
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