namespace MotorcycleRental.Api.Limits
{
    /// <summary>The address a request is counted against.</summary>
    public static class ClientAddress
    {
        private const string ForwardedFor = "X-Forwarded-For";

        /// <summary>
        /// The rightmost entry of X-Forwarded-For, which the ingress of the platform appends with the address it saw
        /// (what is on its left was written by whoever sent the request); with no header, the address of the connection.
        /// </summary>
        public static string Of(HttpContext context)
        {
            var values = context.Request.Headers[ForwardedFor];
            if (values.Count > 0)
            {
                var last = values[^1]?.Split(',')[^1].Trim();
                if (!string.IsNullOrEmpty(last)) return last;
            }

            return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        }
    }
}
