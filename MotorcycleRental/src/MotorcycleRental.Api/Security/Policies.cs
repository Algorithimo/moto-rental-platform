using Microsoft.AspNetCore.Authorization;

namespace MotorcycleRental.Api.Security
{
    /// <summary>Who may call an endpoint, by the roles the token of the caller has. Each endpoint names one of these.</summary>
    public static class Policies
    {
        public const string Administrator = nameof(Administrator);

        public const string Driver = nameof(Driver);
        public const string DriverOrAdministrator = nameof(DriverOrAdministrator);

        private const string AdministratorRole = "admin";
        private const string DriverRole = "driver";

        /// <summary>The same rule in words, for the document of the API. A policy with no words stops the document.</summary>
        public static string WhoMayCall(string? policy) => policy switch
        {
            Administrator => $"the administrator (role `{AdministratorRole}`)",
            Driver => $"a driver (role `{DriverRole}`)",
            DriverOrAdministrator => $"a driver or the administrator (role `{DriverRole}` or `{AdministratorRole}`)",
            null => "anybody who signed in",
            _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, "This policy has no words for the document")
        };

        public static IServiceCollection AddPolicies(this IServiceCollection services)
        {
            services.AddAuthorizationBuilder()
                .AddPolicy(Administrator, policy => policy.RequireRole(AdministratorRole))
                .AddPolicy(Driver, policy => policy.RequireRole(DriverRole))
                .AddPolicy(DriverOrAdministrator, policy => policy.RequireRole(DriverRole, AdministratorRole))
                // an endpoint nobody marked is closed: the open ones say so one by one
                .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
            return services;
        }
    }
}
