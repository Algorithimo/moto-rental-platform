namespace MotorcycleRental.Api.Middleware
{
    /// <summary>
    /// The headers that tell a browser how to protect what it receives (#327). First in the pipeline: what another
    /// middleware answers by itself carries them too.
    /// </summary>
    public class SecurityHeadersMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        private readonly string _policyOfThePage = PolicyOfThePage(configuration["Swagger:TokenUrl"]);

        public Task InvokeAsync(HttpContext context)
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";

            // The page of Swagger is the only thing of the API that a browser renders
            if (context.Request.Path.StartsWithSegments("/swagger"))
            {
                headers.XFrameOptions = "DENY";
                headers.ContentSecurityPolicy = _policyOfThePage;
            }

            return next(context);
        }

        // The one style written inside the page: the colours of the logo of Swagger UI. A new version of it may change the text.
        private const string LogoStyle = "'sha256-RL3ie0nH+Lzz2YNqQN83mnU0J1ot4QL7b99vMdIX99w='";

        /// <summary>The files of the page and nothing else; the sign-in of the page asks the provider, at another origin, for the token.</summary>
        private static string PolicyOfThePage(string? tokenUrl)
        {
            var provider = Uri.TryCreate(tokenUrl, UriKind.Absolute, out var address) ? " " + address.GetLeftPart(UriPartial.Authority) : "";
            return $"default-src 'none'; script-src 'self'; style-src 'self' {LogoStyle}; img-src 'self' data:; " +
                   $"connect-src 'self'{provider}; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        }
    }
}
