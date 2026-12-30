using Microsoft.AspNetCore.Authorization;

namespace MotorcycleRental.Api.Security
{
    /// <summary>Who may call an endpoint, by the roles the token of the caller has. Each endpoint names one of these.</summary>
    public static class Policies
    {
        public const string Administrator = nameof(Administrator);

        private const string AdministratorRole = "admin";

        public static IServiceCollection AddPolicies(this IServiceCollection services)
        {
            services.AddAuthorizationBuilder()
                .AddPolicy(Administrator, policy => policy.RequireRole(AdministratorRole));
            return services;
        }
    }
}
