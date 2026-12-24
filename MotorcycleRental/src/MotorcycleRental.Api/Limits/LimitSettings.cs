namespace MotorcycleRental.Api.Limits
{
    /// <summary>
    /// How many requests a client address may send in a window, and how large a request may be. Chosen by the
    /// settings of the sections "RateLimit" and "RequestLimits".
    /// </summary>
    public sealed record LimitSettings(int PermitsPerWindow, TimeSpan Window, long MaxJsonBodyBytes, long MaxPhotoBytes)
    {
        /// <summary>What the rest of an upload (boundaries, headers of the part) may add to the size of the photo.</summary>
        private const long UploadEnvelopeBytes = 16 * 1024;

        /// <summary>The largest body of an upload of a photo.</summary>
        public long MaxPhotoBodyBytes => MaxPhotoBytes + UploadEnvelopeBytes;

        /// <summary>
        /// Reads the limits. No permits (0 or less) turns the rate limiter off. The window is a minute; the setting
        /// "RateLimit:WindowSeconds" shortens it so that a test does not wait that long.
        /// </summary>
        public static LimitSettings Read(IConfiguration configuration)
        {
            var seconds = configuration.GetValue("RateLimit:WindowSeconds", 60);
            return new LimitSettings(
                configuration.GetValue("RateLimit:PermitsPerMinute", 100),
                TimeSpan.FromSeconds(seconds > 0 ? seconds : 60),
                configuration.GetValue("RequestLimits:MaxJsonBodyBytes", 64L * 1024),
                configuration.GetValue("RequestLimits:MaxPhotoBytes", 5L * 1024 * 1024));
        }
    }
}
