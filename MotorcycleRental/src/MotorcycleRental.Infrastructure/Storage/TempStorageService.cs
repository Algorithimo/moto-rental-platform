using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.ExternalServices;

namespace MotorcycleRental.Infrastructure.Storage
{
    /// <summary>
    /// A folder of the machine, the provider "Folder": for a run with no emulator. In a container it lives as long as the
    /// container does.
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

            _logger.LogInformation("File uploaded: {FileName}", fileName);

            return fileName;
        }

        public Task<IReadOnlyList<string>> ListAsync(string folder)
        {
            var path = PathInsideTheBaseFolder(folder);

            return Task.FromResult<IReadOnlyList<string>>(Directory.Exists(path)
                ? [.. Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                    .Select(file => Path.GetRelativePath(_basePath, file).Replace(Path.DirectorySeparatorChar, '/'))]
                : []);
        }

        public async Task<byte[]?> ReadAsync(string fileName)
        {
            var filePath = PathInsideTheBaseFolder(fileName);
            return File.Exists(filePath) ? await File.ReadAllBytesAsync(filePath) : null;
        }

        public Task TryRemoveAsync(IEnumerable<string> fileNames)
        {
            try
            {
                foreach (var filePath in fileNames.Select(PathInsideTheBaseFolder).Where(File.Exists))
                {
                    File.Delete(filePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Files that are no longer used were not removed");
            }

            return Task.CompletedTask;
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
    }
}
