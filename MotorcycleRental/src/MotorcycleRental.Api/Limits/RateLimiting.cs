using System.Globalization;
using System.Threading.RateLimiting;
using MotorcycleRental.Api.Errors;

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

                options.OnRejected = async (rejected, _) =>
                {
                    var wait = rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                        ? retryAfter
                        : limits.Window;
                    var seconds = ((int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

                    rejected.HttpContext.Response.Headers.RetryAfter = seconds;
                    await ErrorAnswer.Of(StatusCodes.Status429TooManyRequests, $"Too many requests. Try again in {seconds} seconds")
                        .WriteAsync(rejected.HttpContext);
                };
            });
    }
}
