using Microsoft.Extensions.Logging;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Infrastructure.Storage
{
    /// <summary>
    /// Implementação temporária do storage. 
    /// Será substituída por storage real (local/S3/MinIO) na próxima fase.
    /// </summary>
    public class TempStorageService : IStorageService
    {
        private readonly ILogger<TempStorageService> _logger;
        private readonly string _basePath;

        public TempStorageService(ILogger<TempStorageService> logger)
            : this(logger, Path.Combine(Directory.GetCurrentDirectory(), "temp-storage"))
        {
        }

        /// <summary>Stores under the folder given; the tests use a temporary one.</summary>
        public TempStorageService(ILogger<TempStorageService> logger, string basePath)
        {
            _logger = logger;
            _basePath = basePath;

            if (!Directory.Exists(_basePath))
            {
                Directory.CreateDirectory(_basePath);
            }
        }

        public async Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType)
        {
            var filePath = PathInsideTheBaseFolder(fileName);
            var directory = Path.GetDirectoryName(filePath);

            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using (var fileOutputStream = File.Create(filePath))
            {
                await fileStream.CopyToAsync(fileOutputStream);
            }

            _logger.LogInformation("File uploaded (TEMP): {FileName}", fileName);

            // Retornar URL fictícia
            return $"/temp-storage/{fileName}";
        }

        /// <summary>
        /// The full path of the name under the base folder; a name that resolves outside it (parent folders, an
        /// absolute path) is refused. The service makes the names, so this is a second line of defence (#158).
        /// </summary>
        private string PathInsideTheBaseFolder(string fileName)
        {
            var baseFolder = Path.GetFullPath(_basePath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(Path.Combine(baseFolder, fileName));
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

            if (!fullPath.StartsWith(baseFolder, comparison))
            {
                throw new InvalidOperationException("The file name resolves outside the storage folder");
            }

            return fullPath;
        }

        public Task<bool> DeleteFileAsync(string fileUrl)
        {
            _logger.LogInformation("File deleted (TEMP): {FileUrl}", fileUrl);
            return Task.FromResult(true);
        }

        public Task<Stream?> DownloadFileAsync(string fileUrl)
        {
            var memoryStream = new MemoryStream();
            return Task.FromResult<Stream?>(memoryStream);
        }

        public bool IsValidImageFormat(string fileName)
        {
            var extension = Path.GetExtension(fileName)?.ToLower();
            return extension == ".png" || extension == ".bmp";
        }
    }
}