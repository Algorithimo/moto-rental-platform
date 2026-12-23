using Azure.Core;
using Azure.Identity;

namespace MotorcycleRental.Infrastructure.Data
{
    /// <summary>
    /// The token of Microsoft Entra that Azure Database for PostgreSQL accepts in the place of a password, asked
    /// for the managed identity of the platform: the user-assigned one whose client id is given, or the
    /// system-assigned one when there is none.
    /// </summary>
    internal sealed class ManagedIdentityDatabaseTokenProvider : IDatabaseTokenProvider
    {
        public const string Scope = "https://ossrdbms-aad.database.windows.net/.default";

        private static readonly TokenRequestContext Request = new([Scope]);

        private readonly TokenCredential _credential;

        public ManagedIdentityDatabaseTokenProvider(string? clientId)
        {
            _credential = new ManagedIdentityCredential(string.IsNullOrWhiteSpace(clientId)
                ? ManagedIdentityId.SystemAssigned
                : ManagedIdentityId.FromUserAssignedClientId(clientId));
        }

        public async ValueTask<string> GetTokenAsync(CancellationToken cancellationToken)
        {
            var token = await _credential.GetTokenAsync(Request, cancellationToken);
            return token.Token;
        }
    }
}
