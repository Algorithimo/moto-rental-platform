using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;

namespace MotorcycleRental.Infrastructure.Storage
{
    /// <summary>Where the files are stored. Chosen by the setting "Storage:Provider".</summary>
    public enum StorageProvider
    {
        /// <summary>A folder of the machine, for a run with no emulator.</summary>
        Folder,

        /// <summary>A private container of Azure Blob Storage, or of its emulator.</summary>
        AzureBlob
    }

    public static class StorageProviderSetting
    {
        public const string Key = "Storage:Provider";
        public const string ConnectionStringKey = "Storage:ConnectionString";

        /// <summary>
        /// Reads the provider; an absent setting means the folder. An unknown value, or AzureBlob with no connection string
        /// that can be read, stops the start.
        /// </summary>
        public static StorageProvider Read(IConfiguration configuration)
        {
            var value = configuration[Key];

            if (string.IsNullOrWhiteSpace(value))
            {
                return StorageProvider.Folder;
            }

            if (!Enum.TryParse<StorageProvider>(value, ignoreCase: true, out var provider) || !Enum.IsDefined(provider))
            {
                throw new InvalidOperationException(
                    $"The setting {Key} is '{value}'. Accepted values: {string.Join(", ", Enum.GetNames<StorageProvider>())}.");
            }

            if (provider == StorageProvider.AzureBlob && string.IsNullOrWhiteSpace(configuration[ConnectionStringKey]))
            {
                throw new InvalidOperationException($"The setting {Key} is {provider}, which needs the setting {ConnectionStringKey}.");
            }

            if (provider == StorageProvider.AzureBlob && !CanBeRead(configuration[ConnectionStringKey]!))
            {
                throw new InvalidOperationException($"The setting {ConnectionStringKey} is not a connection string of a storage account.");
            }

            return provider;
        }

        /// <summary>The client reads the text when it is created, and calls nobody. Its exception may quote the text, so it stays here.</summary>
        private static bool CanBeRead(string connectionString)
        {
            try
            {
                _ = new BlobServiceClient(connectionString);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
