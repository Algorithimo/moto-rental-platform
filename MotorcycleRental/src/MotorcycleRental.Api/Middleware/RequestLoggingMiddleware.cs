using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.RateLimiting;
using MotorcycleRental.Application.Common;

namespace MotorcycleRental.Api.Middleware
{
    public class RequestLoggingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLoggingMiddleware> _logger;

        public RequestLoggingMiddleware(
            RequestDelegate next,
            ILogger<RequestLoggingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var requestId = Guid.NewGuid().ToString();
            var stopwatch = Stopwatch.StartNew();

            // Add request ID to response headers
            context.Response.Headers.Append("X-Request-ID", requestId);

            // The time spent in the application so far, told to the client as the answer starts (ADR 0010)
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["Server-Timing"] =
                    string.Create(CultureInfo.InvariantCulture, $"app;dur={stopwatch.Elapsed.TotalMilliseconds:0.0##}");
                return Task.CompletedTask;
            });

            try
            {
                await _next(context);
            }
            finally
            {
                stopwatch.Stop();

                // Log response. An endpoint outside the limit of requests (/health) may be asked without end, so its
                // 200 is not written; the mark of the endpoint tells it, whatever way the path was written
                var silent = context.Response.StatusCode == StatusCodes.Status200OK
                    && context.GetEndpoint()?.Metadata.GetMetadata<DisableRateLimitingAttribute>() is not null;

                if (!silent)
                {
                    _logger.LogInformation(
                        "Request completed: {Method} {Path} - Status: {StatusCode} - Duration: {Duration}ms - RequestId: {RequestId}",
                        LogValue.CleanAndCut(context.Request.Method),
                        LogValue.CleanAndCut(context.Request.Path.ToString()),
                        context.Response.StatusCode,
                        stopwatch.ElapsedMilliseconds,
                        requestId
                    );
                }
            }
        }
    }
}