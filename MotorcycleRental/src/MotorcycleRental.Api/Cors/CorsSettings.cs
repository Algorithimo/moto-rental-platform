using Microsoft.Net.Http.Headers;

namespace MotorcycleRental.Api.Cors
{
    /// <summary>The origins a browser may call the API from. Chosen by the setting "Cors:AllowedOrigins".</summary>
    public static class CorsSettings
    {
        public const string Key = "Cors:AllowedOrigins";
        public const string PolicyName = "AllowedOrigins";

        /// <summary>What the CORS middleware answers by itself: an OPTIONS with an origin that asks for a method.</summary>
        public static bool IsPreflight(HttpContext context) =>
            HttpMethods.IsOptions(context.Request.Method)
            && context.Request.Headers.ContainsKey(HeaderNames.Origin)
            && context.Request.Headers.ContainsKey(HeaderNames.AccessControlRequestMethod);

        /// <summary>Reads the list; an absent setting means no origin, and blank entries are ignored.</summary>
        public static string[] AllowedOrigins(IConfiguration configuration) =>
            (configuration.GetSection(Key).Get<string[]>() ?? [])
                .Where(origin => !string.IsNullOrWhiteSpace(origin))
                .Select(origin => origin.Trim())
                .ToArray();
    }
}
