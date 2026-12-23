using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace MotorcycleRental.Infrastructure.Data
{
    /// <summary>
    /// The database signed in with a managed identity: the connection string has no password, and the password of
    /// every new physical connection is the last token read from <see cref="IDatabaseTokenProvider"/>.
    /// </summary>
    internal static class ManagedIdentityDatabase
    {
        /// <summary>The client id of the user-assigned identity, in the variable the platform and the Azure SDK use.</summary>
        public const string ClientIdKey = "AZURE_CLIENT_ID";

        // A token lasts from 5 to 60 minutes and only has to be valid when a connection opens, so it is read
        // again well inside the shortest life; a failure is tried again soon, because meanwhile no connection opens.
        private static readonly TimeSpan RefreshAfterSuccess = TimeSpan.FromMinutes(3);
        private static readonly TimeSpan RefreshAfterFailure = TimeSpan.FromSeconds(5);

        public static IServiceCollection AddDbContextSignedInWithManagedIdentity(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.TryAddSingleton<IDatabaseTokenProvider>(
                _ => new ManagedIdentityDatabaseTokenProvider(configuration[ClientIdKey]));

            services.AddSingleton(provider =>
            {
                var tokens = provider.GetRequiredService<IDatabaseTokenProvider>();
                var builder = new NpgsqlDataSourceBuilder(configuration.GetConnectionString("DefaultConnection"));
                builder.UsePeriodicPasswordProvider(
                    (_, cancellationToken) => tokens.GetTokenAsync(cancellationToken),
                    RefreshAfterSuccess,
                    RefreshAfterFailure);
                return builder.Build();
            });

            services.AddDbContext<AppDbContext>((provider, options) =>
                options.UseNpgsql(
                    provider.GetRequiredService<NpgsqlDataSource>(),
                    b => b.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)
                )
            );

            return services;
        }
    }
}
