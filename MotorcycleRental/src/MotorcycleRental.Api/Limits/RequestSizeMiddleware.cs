using System.Buffers;
using Microsoft.AspNetCore.RateLimiting;
using MotorcycleRental.Api.Errors;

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
            var endpoint = context.GetEndpoint();
            // An endpoint outside the limit of requests (/health) is outside this one too: its body is not looked at,
            // or the client would choose its status and what the log keeps (#256). Such an endpoint must not read one.
            if (endpoint?.Metadata.GetMetadata<DisableRateLimitingAttribute>() is not null)
            {
                await next(context);
                return;
            }

            var isPhoto = endpoint?.Metadata.GetMetadata<PhotoUploadAttribute>() is not null;
            var limit = isPhoto ? limits.MaxPhotoBodyBytes : limits.MaxJsonBodyBytes;
            var request = context.Request;

            var tooLarge = request.ContentLength is { } declared
                ? declared > limit
                : await IsLongerThanAsync(request, limit);

            if (tooLarge)
            {
                await ErrorAnswer.Of(StatusCodes.Status413PayloadTooLarge, "The request body is too large").WriteAsync(context);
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
