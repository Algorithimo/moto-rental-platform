using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using MotorcycleRental.Api.Cors;
using MotorcycleRental.Api.Errors;
using MotorcycleRental.Api.Security;
using MotorcycleRental.Application.LiveUpdates;
using MotorcycleRental.Infrastructure.LiveUpdates;

namespace MotorcycleRental.Api.LiveUpdates
{
    /// <summary>The live channel of the API (ADR 0012): one address for each role, over WebSocket only.</summary>
    public static class LiveEndpoints
    {
        public const string DriverPath = "/api/live/driver";
        public const string AdministratorPath = "/api/live/administrator";

        /// <summary>With "LiveUpdates:Enabled" off nothing is registered, and the addresses do not exist.</summary>
        public static IServiceCollection AddLiveUpdates(this IServiceCollection services, IConfiguration configuration)
        {
            var settings = LiveUpdatesSetting.Read(configuration);
            if (!settings.Enabled) return services;

            services.AddSignalR();
            services.AddSingleton<IUserIdProvider, PersonOfTheToken>();
            services.AddSingleton(settings);
            services.AddSingleton<LiveConnections>();
            services.AddSingleton<ILiveChannel, LiveChannel>();
            services.AddSingleton<LiveChangeRound>();
            services.AddHostedService<LiveUpdatesService>();
            return services;
        }

        public static void MapLiveUpdates(this WebApplication app)
        {
            if (app.Services.GetService<LiveConnections>() is null) return;

            // The library adds it only inside its own endpoints, and what is asked below comes before them
            app.UseWebSockets();
            Map<DriverHub>(app, DriverPath, Policies.Driver);
            Map<AdministratorHub>(app, AdministratorPath, Policies.Administrator);
        }

        private static void Map<THub>(WebApplication app, string path, string policy) where THub : LiveHub =>
            app.MapHub<THub>(path, options =>
                {
                    options.Transports = HttpTransportType.WebSockets;
                    options.CloseOnAuthenticationExpiration = true;
                })
                .RequireAuthorization(policy)
                .Add(endpoint =>
                {
                    var open = endpoint.RequestDelegate!;
                    endpoint.RequestDelegate = async context =>
                    {
                        if (await RefusalAsync(context) is { } refusal) await refusal.WriteAsync(context);
                        else await open(context);
                    };
                });

        /// <summary>
        /// Why nothing opens, in the shape of every refusal (D305). It runs after the role was asked. The negotiation is refused
        /// too: what one instance answers to it is useless in another.
        /// </summary>
        private static async Task<ErrorAnswer?> RefusalAsync(HttpContext context)
        {
            if (!context.WebSockets.IsWebSocketRequest || context.GetEndpoint()?.Metadata.GetMetadata<NegotiateMetadata>() is not null)
            {
                return HttpMethods.IsGet(context.Request.Method)
                    ? ErrorAnswer.Of(StatusCodes.Status400BadRequest, "Live updates are served only over WebSocket. Open this address as a WebSocket.")
                    : ErrorAnswer.From(StatusCodes.Status405MethodNotAllowed);
            }

            // CORS does not cover a WebSocket: the same list is asked here. A program that is not a browser sends no origin
            if (context.Request.Headers.Origin is not { Count: > 0 } origin) return null;
            var pages = await context.RequestServices.GetRequiredService<ICorsPolicyProvider>().GetPolicyAsync(context, CorsSettings.PolicyName);
            return pages!.IsOriginAllowed(origin.ToString())
                ? null
                : ErrorAnswer.Of(StatusCodes.Status403Forbidden, "Live updates are not open to the page of another site. Use the page of this platform.");
        }
    }
}
