using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using MotorcycleRental.Domain.Entities;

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
            options.BackchannelTimeout = settings.ProviderCallLimit;
            options.Audience = settings.Audience;
            options.TokenValidationParameters.ClockSkew = settings.ClockTolerance;

            // By default the issuer written in the document of the provider is believed too, and a wrong setting refuses nobody
            options.TokenValidationParameters.IssuerValidator = (issuer, _, _) => issuer == settings.Issuer
                ? issuer
                : throw new SecurityTokenInvalidIssuerException("The issuer of the token is not the one of the setting");

            // The client is not told what was wrong with its token
            options.IncludeErrorDetails = false;

            // Changed together: with the names of the token kept, the role is read by the name the provider gives it
            options.MapInboundClaims = false;
            options.TokenValidationParameters.RoleClaimType = settings.RoleClaim;

            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context => BeforeTheTokenIsReadAsync(context, settings.KeysWaitLimit),
                OnTokenValidated = AfterTheTokenIsBelievedAsync
            };
        }

        /// <summary>A token that does not say who is not a sign-in: everything a driver owns is found by that id (#29).</summary>
        private static Task AfterTheTokenIsBelievedAsync(TokenValidatedContext context)
        {
            var subject = context.Principal?.Subject();
            if (string.IsNullOrWhiteSpace(subject) || subject.Length > Driver.LongestSubject)
            {
                context.Fail("The token does not say who the person is");
            }

            return Task.CompletedTask;
        }

        private static async Task BeforeTheTokenIsReadAsync(MessageReceivedContext context, TimeSpan keysWaitLimit)
        {
            // A public endpoint does not read the token: it answers also while the provider is down
            if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            {
                context.NoResult();
                return;
            }

            // A browser cannot put a header on a WebSocket, so its token comes in the address: there, and nowhere else (D306)
            if (context.Request.Headers.Authorization.Count == 0 && context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<HubMetadata>() is not null)
            {
                context.Token = context.Request.Query["access_token"];
            }

            if (string.IsNullOrEmpty(context.Token)
                && !context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return;

            // Keys that cannot be read are a failure of ours and leave here as one: the library would answer 401, and
            // send a person with a good token to sign in again at a provider that is down. Once in memory, nobody waits.
            // The limit is given twice: to who waits in line, which the library lets leave, and to the wait itself, because
            // the library does not cancel a reading that began. That one ends by its own limit and serves the next request
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(context.HttpContext.RequestAborted);
            limit.CancelAfter(keysWaitLimit);
            await context.Options.ConfigurationManager!.GetConfigurationAsync(limit.Token).WaitAsync(limit.Token);
        }
    }
}
