using System.Buffers;
using MotorcycleRental.Application.DTOs.Common;

namespace MotorcycleRental.Api.Limits
{
    /// <summary>
    /// Answers 413 to a body over its limit before anything reads it. A declared length is enough, since the server
    /// does not read past it; a body with no declared length is read up to the limit and kept for the endpoint.
    /// It does not use the limit of the web server, which the test server does not have and which model binding
    /// turns into a 400.
    /// </summary>
    public class RequestSizeMiddleware(RequestDelegate next, LimitSettings limits)
    {
        public async Task InvokeAsync(HttpContext context)
        {
            var isPhoto = context.GetEndpoint()?.Metadata.GetMetadata<PhotoUploadAttribute>() is not null;
            var limit = isPhoto ? limits.MaxPhotoBodyBytes : limits.MaxJsonBodyBytes;
            var request = context.Request;

            var tooLarge = request.ContentLength is { } declared
                ? declared > limit
                : await IsLongerThanAsync(request, limit);

            if (tooLarge)
            {
                context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                await context.Response.WriteAsJsonAsync(
                    ApiResponse<object>.FailureResponse("The request body is too large"), context.RequestAborted);
                return;
            }

            await next(context);
        }

        private static async Task<bool> IsLongerThanAsync(HttpRequest request, long limit)
        {
            // kept in memory while small and in a temporary file after that, removed at the end of the request
            request.EnableBuffering();
            var buffer = ArrayPool<byte>.Shared.Rent(16 * 1024);
            try
            {
                long total = 0;
                int read;
                while ((read = await request.Body.ReadAsync(buffer, request.HttpContext.RequestAborted)) > 0)
                {
                    total += read;
                    if (total > limit) return true;
                }

                request.Body.Position = 0;
                return false;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }
}
