namespace MotorcycleRental.Api.Security
{
    /// <summary>
    /// The identity provider the API believes, and what it reads in a token. Chosen by the settings of the section
    /// "Authentication". No setting turns the protection off.
    /// </summary>
    public sealed record AuthenticationSettings(string Issuer, string MetadataAddress, string Audience, string RoleClaim, bool RequireHttpsMetadata)
    {
        public const string IssuerKey = "Authentication:Issuer";

        /// <summary>How far the clocks of the API and of the provider may be from each other. Only a test changes it.</summary>
        public TimeSpan ClockTolerance { get; init; } = TimeSpan.FromSeconds(30);

        /// <summary>How long one call to the provider may take. Only a test changes it.</summary>
        public TimeSpan ProviderCallLimit { get; init; } = TimeSpan.FromSeconds(5);

        /// <summary>How long a request waits for the keys, the line behind other requests included. Only a test changes it.</summary>
        public TimeSpan KeysWaitLimit { get; init; } = TimeSpan.FromSeconds(10);

        /// <summary>Reads the settings; with no issuer nobody could be believed, so its absence stops the start.</summary>
        public static AuthenticationSettings Read(IConfiguration configuration)
        {
            var issuer = configuration[IssuerKey];
            if (string.IsNullOrWhiteSpace(issuer))
            {
                throw new InvalidOperationException(
                    $"The setting {IssuerKey} is missing. It is the issuer written in the tokens of the identity provider, for example http://localhost:8180/realms/moto-rental.");
            }

            return new AuthenticationSettings(
                issuer,
                configuration["Authentication:MetadataAddress"] ?? $"{issuer.TrimEnd('/')}/.well-known/openid-configuration",
                configuration["Authentication:Audience"] ?? "moto-rental-api",
                configuration["Authentication:RoleClaim"] ?? "roles",
                configuration.GetValue("Authentication:RequireHttpsMetadata", true));
        }
    }
}
