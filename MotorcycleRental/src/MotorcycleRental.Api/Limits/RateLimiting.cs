using System.Globalization;
using System.Threading.RateLimiting;
using MotorcycleRental.Application.DTOs.Common;

namespace MotorcycleRental.Api.Limits
{
    public static class RateLimiting
    {
        /// <summary>
        /// A fixed window for each client address, over every endpoint that does not disable it. Over the limit the
        /// answer is 429 with Retry-After, which the limiter of the framework gives as the length of the window: the
        /// window has ended by then.
        /// </summary>
        public static IServiceCollection AddClientRateLimiter(this IServiceCollection services, LimitSettings limits) =>
            services.AddRateLimiter(options =>
            {
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    limits.PermitsPerWindow <= 0
                        ? RateLimitPartition.GetNoLimiter(string.Empty)
                        : RateLimitPartition.GetFixedWindowLimiter(ClientAddress.Of(context), _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = limits.PermitsPerWindow,
                            Window = limits.Window,
                            QueueLimit = 0,
                        }));

                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (rejected, cancellationToken) =>
                {
                    var wait = rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                        ? retryAfter
                        : limits.Window;
                    var seconds = ((int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

                    rejected.HttpContext.Response.Headers.RetryAfter = seconds;
                    await rejected.HttpContext.Response.WriteAsJsonAsync(
                        ApiResponse<object>.FailureResponse($"Too many requests. Try again in {seconds} seconds"),
                        cancellationToken);
                };
            });
    }
}
