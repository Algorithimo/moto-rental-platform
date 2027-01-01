namespace MotorcycleRental.Application.ExternalServices
{
    /// <summary>
    /// Where the files live. A name has folders separated by "/" and is made by the platform, never by who sends the file.
    /// </summary>
    public interface IStorageService
    {
        /// <summary>Stores the file, over one of the same name, and returns the name; throws when it could not.</summary>
        Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType);

        /// <summary>The names under the folder; none when there is no such folder. Throws when the storage does not answer.</summary>
        Task<IReadOnlyList<string>> ListAsync(string folder);

        /// <summary>The whole content, or null when there is no file of this name. Throws when the storage does not answer.</summary>
        Task<byte[]?> ReadAsync(string fileName);

        /// <summary>
        /// Never throws: at the first failure it stops, logs one warning and leaves the rest where it is. A name that is
        /// not there counts as removed.
        /// </summary>
        Task TryRemoveAsync(IEnumerable<string> fileNames);
    }
}
