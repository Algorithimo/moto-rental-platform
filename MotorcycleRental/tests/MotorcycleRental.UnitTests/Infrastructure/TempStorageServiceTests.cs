using Microsoft.Extensions.Logging;
using MotorcycleRental.Infrastructure.Storage;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>
/// The provider that stores in a folder (#24). The storage refuses a name that resolves outside its folder (#158). The service never makes such a name; this is
/// the second line of defence. Each test works in a folder of its own, removed at the end.
/// </summary>
public sealed class TempStorageServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"storage-test-{Guid.NewGuid():N}");
    private readonly string _basePath;
    private readonly RecordingLogger<TempStorageService> _log = new();
    private readonly TempStorageService _storage;

    public TempStorageServiceTests()
    {
        _basePath = Path.Combine(_root, "temp-storage");
        _storage = new TempStorageService(_log, _basePath);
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
        var name = await UploadAsync("cnh/driver/photo.png");

        Assert.Equal("cnh/driver/photo.png", name);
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

    [Fact]
    public async Task The_list_has_the_names_of_one_folder_as_they_were_stored()
    {
        foreach (var name in new[] { "cnh/1/a.png", "cnh/1/b.bmp", "cnh/10/c.png" }) await UploadAsync(name);

        Assert.Equal(["cnh/1/a.png", "cnh/1/b.bmp"], (await _storage.ListAsync("cnh/1")).Order(StringComparer.Ordinal));
        Assert.Empty(await _storage.ListAsync("cnh/2"));
    }

    [Fact]
    public async Task A_file_is_read_whole_and_one_that_is_not_there_is_null()
    {
        await UploadAsync("cnh/1/a.png");

        Assert.Equal([1, 2, 3], await _storage.ReadAsync("cnh/1/a.png"));
        Assert.Null(await _storage.ReadAsync("cnh/1/b.png"));
        Assert.Null(await _storage.ReadAsync("cnh/2/a.png"));
    }

    [Fact]
    public async Task A_removal_takes_the_names_given_and_one_that_is_not_there_counts_as_removed()
    {
        foreach (var name in new[] { "cnh/1/a.png", "cnh/1/b.png" }) await UploadAsync(name);

        await _storage.TryRemoveAsync(["cnh/2/x.png", "cnh/1/a.png", "cnh/1/a.png"]);

        Assert.Equal(["cnh/1/b.png"], await _storage.ListAsync("cnh/1"));
        Assert.DoesNotContain(_log.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task A_removal_that_fails_does_not_throw_logs_one_warning_and_leaves_the_rest()
    {
        await UploadAsync("cnh/1/a.png");
        var outside = Path.Combine(_root, "outside.png");
        await File.WriteAllBytesAsync(outside, [1], TestContext.Current.CancellationToken);

        await _storage.TryRemoveAsync(["../outside.png", "cnh/1/a.png"]);

        Assert.True(File.Exists(outside), "a file outside the folder was removed");
        Assert.Equal(["cnh/1/a.png"], await _storage.ListAsync("cnh/1"));
        var warning = Assert.Single(_log.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.IsType<InvalidOperationException>(warning.Exception);
    }

    [Fact]
    public async Task A_list_and_a_reading_outside_the_storage_folder_are_refused()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.ListAsync("cnh/../.."));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.ReadAsync("../outside.png"));
    }
}
