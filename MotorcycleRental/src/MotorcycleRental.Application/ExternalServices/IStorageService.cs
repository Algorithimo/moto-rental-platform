namespace MotorcycleRental.Application.ExternalServices
{
    public interface IStorageService
    {
        Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType);
        Task<bool> DeleteFileAsync(string fileUrl);
        Task<Stream?> DownloadFileAsync(string fileUrl);
    }
}