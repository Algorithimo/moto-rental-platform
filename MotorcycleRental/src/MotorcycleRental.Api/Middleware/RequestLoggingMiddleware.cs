using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.RateLimiting;
using MotorcycleRental.Api.Limits;
using MotorcycleRental.Api.Security;
using MotorcycleRental.Application.Common;

namespace MotorcycleRental.Api.Middleware
{
    public class RequestLoggingMiddleware
    {
        private const long NeverWarned = long.MinValue;
        private static readonly object PastTheLimit = new();

        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLoggingMiddleware> _logger;
        private readonly LimitSettings _limits;
        private readonly TimeProvider _clock;

        // when the refusals were last told, as a timestamp of the clock: one for the process, whatever the address
        private long _warnedAt = NeverWarned;

        public RequestLoggingMiddleware(
            RequestDelegate next,
            ILogger<RequestLoggingMiddleware> logger,
            LimitSettings limits,
            TimeProvider clock)
        {
            _next = next;
            _logger = logger;
            _limits = limits;
            _clock = clock;
        }

        /// <summary>Runs right after the limiter and marks the request that it let through.</summary>
        public static Task MarkPastTheLimit(HttpContext context, RequestDelegate next)
        {
            context.Items[PastTheLimit] = true;
            return next(context);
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

                // Log response. Refusals by the limit come without end, so they write no entry each. Only the limiter
                // answers 429; for a client that had left before it ran, it sets no status, and the 200 is not true
                var status = context.Response.StatusCode;
                var refused = status == StatusCodes.Status429TooManyRequests
                    || (status == StatusCodes.Status200OK
                        && context.RequestAborted.IsCancellationRequested
                        && !context.Items.ContainsKey(PastTheLimit));

                // An endpoint outside the limit of requests (/health) may be asked without end, so its 200 is not
                // written; the mark of the endpoint tells it, whatever way the path was written
                var silent = status == StatusCodes.Status200OK
                    && context.GetEndpoint()?.Metadata.GetMetadata<DisableRateLimitingAttribute>() is not null;

                if (refused)
                {
                    WarnOncePerWindow(context, requestId);
                }
                else if (!silent)
                {
                    _logger.LogInformation(
                        "Request completed: {Method} {Path} - Status: {StatusCode} - Duration: {Duration}ms - Caller: {Caller} - RequestId: {RequestId}",
                        LogValue.CleanAndCut(context.Request.Method),
                        LogValue.CleanAndCut(context.Request.Path.ToString()),
                        status,
                        stopwatch.ElapsedMilliseconds,
                        // the id of the person in the provider, and nothing else of the token: no name and no e-mail
                        LogValue.CleanAndCut(context.User.Subject() ?? "anonymous"),
                        requestId
                    );
                }
            }
        }

        private void WarnOncePerWindow(HttpContext context, string requestId)
        {
            var now = _clock.GetTimestamp();
            var last = Interlocked.Read(ref _warnedAt);

            // of the refusals that arrive together, the exchange lets one through
            if ((last != NeverWarned && _clock.GetElapsedTime(last, now) < _limits.Window)
                || Interlocked.CompareExchange(ref _warnedAt, now, last) != last)
            {
                return;
            }

            _logger.LogWarning(
                "Limit of requests reached: {Method} {Path} - Status: {StatusCode} - RequestId: {RequestId}. Other refusals are not written for {Seconds} seconds",
                LogValue.CleanAndCut(context.Request.Method),
                LogValue.CleanAndCut(context.Request.Path.ToString()),
                StatusCodes.Status429TooManyRequests,
                requestId,
                _limits.Window.TotalSeconds
            );
        }
    }
}