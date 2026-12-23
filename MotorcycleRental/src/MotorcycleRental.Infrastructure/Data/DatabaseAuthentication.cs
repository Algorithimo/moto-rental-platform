using Microsoft.Extensions.Configuration;

namespace MotorcycleRental.Infrastructure.Data
{
    /// <summary>How the application signs in to the database. Chosen by the setting "Database:Authentication".</summary>
    public enum DatabaseAuthentication
    {
        /// <summary>The password comes in the connection string.</summary>
        Password,

        /// <summary>The connection string has no password: each new connection signs in with a token of a managed identity.</summary>
        ManagedIdentity
    }

    public static class DatabaseAuthenticationSetting
    {
        public const string Key = "Database:Authentication";

        /// <summary>Reads the way of signing in; an absent setting means the password, an unknown value stops the start.</summary>
        public static DatabaseAuthentication Read(IConfiguration configuration)
        {
            var value = configuration[Key];

            if (string.IsNullOrWhiteSpace(value))
            {
                return DatabaseAuthentication.Password;
            }

            if (Enum.TryParse<DatabaseAuthentication>(value, ignoreCase: true, out var authentication) && Enum.IsDefined(authentication))
            {
                return authentication;
            }

            throw new InvalidOperationException(
                $"The setting {Key} is '{value}'. Accepted values: {string.Join(", ", Enum.GetNames<DatabaseAuthentication>())}.");
        }
    }
}
