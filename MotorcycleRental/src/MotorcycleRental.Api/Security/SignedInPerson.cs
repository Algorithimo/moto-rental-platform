using System.Security.Claims;
using MotorcycleRental.Application.Common;

namespace MotorcycleRental.Api.Security
{
    /// <summary>What the API reads of a person in a token. The names of the claims are of the provider (MapInboundClaims is off).</summary>
    public static class SignedInPerson
    {
        /// <summary>The id of the person in the provider; null for who did not sign in.</summary>
        public static string? Subject(this ClaimsPrincipal user) => user.FindFirst("sub")?.Value;

        /// <summary>Who asks, for the services. Only an endpoint that asks for a sign-in has one.</summary>
        public static Caller Caller(this ClaimsPrincipal user) => new(user.Subject()!, user.IsInRole(Policies.AdministratorRole));
    }
}
