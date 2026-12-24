using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Infrastructure.Storage;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>
/// The storage refuses a name that resolves outside its folder (#158). The service never makes such a name; this is
/// the second line of defence. Each test works in a folder of its own, removed at the end.
/// </summary>
public sealed class TempStorageServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"storage-test-{Guid.NewGuid():N}");
    private readonly string _basePath;
    private readonly TempStorageService _storage;

    public TempStorageServiceTests()
    {
        _basePath = Path.Combine(_root, "temp-storage");
        _storage = new TempStorageService(NullLogger<TempStorageService>.Instance, _basePath);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private Task<string> UploadAsync(string fileName) =>
        _storage.UploadFileAsync(new MemoryStream([1, 2, 3]), fileName, "image/png");

    [Fact]
    public async Task A_name_inside_the_storage_folder_is_written_there()
    {
        var url = await UploadAsync("cnh/driver/photo.png");

        Assert.Equal("/temp-storage/cnh/driver/photo.png", url);
        Assert.True(File.Exists(Path.Combine(_basePath, "cnh", "driver", "photo.png")));
    }

    [Theory]
    [InlineData("cnh/driver/../../../escaped.png")]
    [InlineData("../escaped.png")]
    public async Task A_name_that_resolves_outside_the_storage_folder_is_refused(string fileName)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => UploadAsync(fileName));

        Assert.False(File.Exists(Path.Combine(_root, "escaped.png")));
        Assert.Empty(Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task An_absolute_name_is_refused()
    {
        var outside = Path.Combine(_root, "escaped.png");

        await Assert.ThrowsAsync<InvalidOperationException>(() => UploadAsync(outside));

        Assert.False(File.Exists(outside));
    }

    [Fact]
    public async Task A_name_of_a_sibling_folder_that_starts_like_the_storage_folder_is_refused()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => UploadAsync("../temp-storage-other/escaped.png"));

        Assert.False(Directory.Exists(Path.Combine(_root, "temp-storage-other")));
    }

    [Theory]
    [InlineData("photo.png")]
    [InlineData("photo.BMP")]
    public void PNG_and_BMP_are_accepted_formats(string fileName) => Assert.True(_storage.IsValidImageFormat(fileName));

    [Theory]
    [InlineData("photo.gif")]
    [InlineData("photo")]
    public void Other_formats_are_refused(string fileName) => Assert.False(_storage.IsValidImageFormat(fileName));
}
