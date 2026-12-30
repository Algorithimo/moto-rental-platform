using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace MotorcycleRental.Api.Security
{
    /// <summary>How the API knows who calls: a token signed by the identity provider of the settings.</summary>
    public static class TokenAuthentication
    {
        public static IServiceCollection AddTokenAuthentication(this IServiceCollection services)
        {
            // Read when first asked, and not here: a tool that only builds the API has no issuer
            services.AddSingleton(provider => AuthenticationSettings.Read(provider.GetRequiredService<IConfiguration>()));

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<AuthenticationSettings>(Configure);
            return services;
        }

        private static void Configure(JwtBearerOptions options, AuthenticationSettings settings)
        {
            options.MetadataAddress = settings.MetadataAddress;
            options.RequireHttpsMetadata = settings.RequireHttpsMetadata;
            options.Audience = settings.Audience;

            // Changed together: with the names of the token kept, the role is read by the name the provider gives it
            options.MapInboundClaims = false;
            options.TokenValidationParameters.RoleClaimType = settings.RoleClaim;

            options.Events = new JwtBearerEvents { OnMessageReceived = BeforeTheTokenIsRead };
        }

        private static Task BeforeTheTokenIsRead(MessageReceivedContext context)
        {
            // A public endpoint does not read the token: it answers also while the provider is down
            if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null) context.NoResult();
            return Task.CompletedTask;
        }
    }
}
