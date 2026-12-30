using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.ExternalServices;

namespace MotorcycleRental.Infrastructure.Storage
{
    /// <summary>
    /// A private container of Azure Blob Storage, or of its emulator: the provider "AzureBlob". The first upload makes the
    /// container, so the API starts with the storage down. What the client throws passes, and is answered 500.
    /// </summary>
    public sealed class BlobStorageService(BlobContainerClient container, BlobClientOptions options, ILogger<BlobStorageService> logger) : IStorageService
    {
        public const string ContainerName = "licence-photos";

        /// <summary>Two tries of five seconds: a storage that does not answer is given up in about eleven.</summary>
        public static BlobClientOptions ClientOptions() => new()
        {
            Retry = { NetworkTimeout = TimeSpan.FromSeconds(5), MaxRetries = 1 }
        };

        /// <summary>
        /// A content that stops in the middle is opened again by the client, up to five times whatever the options say, so the
        /// whole of a reading has a limit: the time of the tries of its start, and two seconds for the wait between them.
        /// </summary>
        public static TimeSpan LimitOfARead(BlobClientOptions options) =>
            options.Retry.NetworkTimeout * (options.Retry.MaxRetries + 1) + TimeSpan.FromSeconds(2);

        public async Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType)
        {
            // With no condition a second try writes over what the first one stored
            var upload = new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } };
            var blob = container.GetBlobClient(fileName);
            var start = fileStream.Position;

            try
            {
                await blob.UploadAsync(fileStream, upload);
            }
            catch (RequestFailedException ex) when (ex.ErrorCode == BlobErrorCode.ContainerNotFound)
            {
                await container.CreateIfNotExistsAsync(PublicAccessType.None);
                fileStream.Position = start;
                await blob.UploadAsync(fileStream, upload);
            }

            return fileName;
        }

        public async Task<IReadOnlyList<string>> ListAsync(string folder)
        {
            var names = new List<string>();
            try
            {
                await foreach (var blob in container.GetBlobsAsync(BlobTraits.None, BlobStates.None, $"{folder}/", CancellationToken.None))
                {
                    names.Add(blob.Name);
                }
            }
            catch (RequestFailedException ex) when (ex.ErrorCode == BlobErrorCode.ContainerNotFound)
            {
                // nothing was uploaded yet
            }

            return names;
        }

        public async Task<byte[]?> ReadAsync(string fileName)
        {
            using var limit = new CancellationTokenSource(LimitOfARead(options));
            try
            {
                var content = await container.GetBlobClient(fileName).DownloadContentAsync(limit.Token);
                return content.Value.Content.ToArray();
            }
            catch (RequestFailedException ex) when (ex.ErrorCode == BlobErrorCode.BlobNotFound || ex.ErrorCode == BlobErrorCode.ContainerNotFound)
            {
                return null;
            }
        }

        public async Task TryRemoveAsync(IEnumerable<string> fileNames)
        {
            try
            {
                foreach (var fileName in fileNames)
                {
                    await container.GetBlobClient(fileName).DeleteIfExistsAsync();
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Files that are no longer used were not removed");
            }
        }
    }
}
