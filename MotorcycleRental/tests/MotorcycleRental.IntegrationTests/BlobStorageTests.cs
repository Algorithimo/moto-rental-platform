using System.Net;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Infrastructure.Storage;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The storage of the photos against the emulator (#24). Each test has a container of its own, that nobody made before,
/// and a door under the client that makes the storage fail.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class BlobStorageTests : IDisposable
{
    private static readonly TimeSpan ShortTry = TimeSpan.FromSeconds(0.5);

    private readonly StorageDoor _door = new();
    private readonly RecordedLog _log = new();
    private readonly BlobContainerClient _container;
    private readonly BlobStorageService _storage;
    private readonly string _name = $"photos-{Guid.NewGuid():N}";
    private readonly ApiFixture _api;

    public BlobStorageTests(ApiFixture api)
    {
        _api = api;
        _container = new BlobContainerClient(api.StorageConnectionString, _name);
        _storage = StorageAt(api.StorageConnectionString, _door.Options(ShortTry));
    }

    private BlobStorageService StorageAt(string connectionString, BlobClientOptions options) =>
        new(new BlobContainerClient(connectionString, _name, options), options, new Logger<BlobStorageService>(_log));

    public void Dispose() => _door.Dispose();

    private Task<string> UploadAsync(string name, byte[]? content = null) =>
        _storage.UploadFileAsync(new MemoryStream(content ?? Photos.Png), name, "image/png");

    private async Task<string[]> StoredAsync() => (await _container.GetBlobsAsync(cancellationToken: TestContext.Current.CancellationToken)
        .Select(blob => blob.Name).ToListAsync(TestContext.Current.CancellationToken)).ToArray();

    [Fact]
    public async Task The_first_upload_makes_a_private_container_and_stores_the_photo_with_its_content_type()
    {
        var name = await UploadAsync("cnh/1/a.png");

        Assert.Equal("cnh/1/a.png", name);
        var stored = (await _container.GetBlobClient(name).DownloadContentAsync(TestContext.Current.CancellationToken)).Value;
        Assert.Equal(Photos.Png, stored.Content.ToArray());
        Assert.Equal("image/png", stored.Details.ContentType);

        var access = await _container.GetAccessPolicyAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(PublicAccessType.None, access.Value.BlobPublicAccess);
        using var anybody = new HttpClient();
        using var refused = await anybody.GetAsync(_container.GetBlobClient(name).Uri, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [Fact]
    public async Task The_list_has_the_names_of_one_folder_only()
    {
        foreach (var name in new[] { "cnh/1/a.png", "cnh/1/b.png", "cnh/10/c.png" }) await UploadAsync(name);

        Assert.Equal(["cnh/1/a.png", "cnh/1/b.png"], (await _storage.ListAsync("cnh/1")).Order(StringComparer.Ordinal));
        Assert.Empty(await _storage.ListAsync("cnh/2"));
    }

    [Fact]
    public async Task A_photo_is_read_whole_and_one_that_is_not_there_is_null()
    {
        await UploadAsync("cnh/1/a.png");

        Assert.Equal(Photos.Png, await _storage.ReadAsync("cnh/1/a.png"));
        Assert.Null(await _storage.ReadAsync("cnh/1/b.png"));
    }

    /// <summary>The emulator, as Azure, answers 404 for an account it does not have: it is not a photo that is missing.</summary>
    [Fact]
    public async Task A_reading_at_an_account_that_does_not_exist_throws()
    {
        var elsewhere = StorageAt(_api.StorageConnectionString.Replace(new BlobServiceClient(_api.StorageConnectionString).AccountName, "nobody"), _door.Options(ShortTry));

        var error = await Assert.ThrowsAsync<RequestFailedException>(() => elsewhere.ReadAsync("cnh/1/a.png"));

        Assert.Equal((404, "ResourceNotFound"), (error.Status, error.ErrorCode));
    }

    [Fact]
    public async Task Before_the_first_upload_there_is_nothing_and_nothing_fails()
    {
        Assert.Empty(await _storage.ListAsync("cnh/1"));
        Assert.Null(await _storage.ReadAsync("cnh/1/a.png"));
        await _storage.TryRemoveAsync(["cnh/1/a.png"]);

        Assert.Empty(_log.Entries);
        Assert.False(await _container.ExistsAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_removal_takes_the_names_given_and_one_already_removed_is_no_failure()
    {
        foreach (var name in new[] { "cnh/1/a.png", "cnh/1/b.png", "cnh/1/c.png" }) await UploadAsync(name);

        await _storage.TryRemoveAsync(["cnh/1/a.png"]);
        await _storage.TryRemoveAsync(["cnh/1/a.png", "cnh/1/b.png"]);

        Assert.Equal(["cnh/1/c.png"], await StoredAsync());
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public async Task Two_first_uploads_together_make_the_container_once_and_both_are_stored()
    {
        await Together.RunAsync(Enumerable.Range(1, 8).Select(i => (Func<Task<string>>)(() => UploadAsync($"cnh/{i}/a.png"))));

        Assert.Equal(8, (await StoredAsync()).Length);
    }

    [Fact]
    public async Task With_nobody_listening_each_operation_throws_and_a_removal_only_warns()
    {
        var storage = StorageAt("DefaultEndpointsProtocol=http;AccountName=suite;AccountKey=c3VpdGU=;BlobEndpoint=http://127.0.0.1:1/suite;",
            BlobStorageService.ClientOptions());

        // together, because a refused connection takes two seconds on Windows
        await Task.WhenAll(
            Assert.ThrowsAsync<AggregateException>(() => storage.UploadFileAsync(new MemoryStream(Photos.Png), "cnh/1/a.png", "image/png")),
            Assert.ThrowsAsync<AggregateException>(() => storage.ListAsync("cnh/1")),
            Assert.ThrowsAsync<AggregateException>(() => storage.ReadAsync("cnh/1/a.png")),
            storage.TryRemoveAsync(["cnh/1/a.png"]));

        Assert.Equal(LogLevel.Warning, Assert.Single(_log.Entries).Level);
    }

    [Theory]
    [InlineData(StorageCall.Upload)]
    [InlineData(StorageCall.List)]
    [InlineData(StorageCall.Read)]
    public async Task A_storage_that_never_answers_is_given_up_after_two_tries(StorageCall call)
    {
        await UploadAsync("cnh/1/a.png");
        var before = _door.Calls.Count;
        _door.Fail(call, StorageFailure.Silent);

        var error = await Record.ExceptionAsync(() => call switch
        {
            StorageCall.Upload => UploadAsync("cnh/1/b.png"),
            StorageCall.List => _storage.ListAsync("cnh/1"),
            _ => (Task)_storage.ReadAsync("cnh/1/a.png"),
        });

        Assert.True(error is AggregateException or OperationCanceledException, $"{error?.GetType()}");
        Assert.Equal([call, call], _door.Calls.Skip(before));
    }

    [Fact]
    public async Task A_reading_that_stops_in_the_middle_ends_at_the_limit_of_the_whole_reading()
    {
        await UploadAsync("cnh/1/a.png");
        _door.Fail(StorageCall.Read, StorageFailure.StopsHalfWay);
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var error = await Record.ExceptionAsync(() => _storage.ReadAsync("cnh/1/a.png"));

        Assert.IsAssignableFrom<OperationCanceledException>(error);
        // two tries of half a second and two seconds more
        Assert.InRange(clock.Elapsed.TotalSeconds, 2.5, 6);
        _door.Open();
        Assert.Equal(Photos.Png, await _storage.ReadAsync("cnh/1/a.png"));
    }

    [Fact]
    public async Task An_upload_whose_answer_was_lost_is_tried_again_over_the_same_name()
    {
        await UploadAsync("cnh/1/a.png");
        _door.Fail(StorageCall.Upload, StorageFailure.AnswerLost, times: 1);

        await UploadAsync("cnh/1/b.png");

        Assert.Equal(1, _door.Failed);
        Assert.Equal(["cnh/1/a.png", "cnh/1/b.png"], await StoredAsync());
        Assert.Equal(Photos.Png, await _storage.ReadAsync("cnh/1/b.png"));
    }

    [Theory]
    [InlineData(StorageFailure.Unavailable, typeof(RequestFailedException))]
    [InlineData(StorageFailure.Refused, typeof(AggregateException))]
    [InlineData(StorageFailure.Silent, typeof(AggregateException))]
    public async Task A_removal_that_fails_does_not_throw_warns_once_and_leaves_the_rest(StorageFailure failure, Type logged)
    {
        foreach (var name in new[] { "cnh/1/a.png", "cnh/1/b.png" }) await UploadAsync(name);
        _door.Fail(StorageCall.Remove, failure);

        await _storage.TryRemoveAsync(["cnh/1/a.png", "cnh/1/b.png"]);

        var warning = Assert.Single(_log.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.IsType(logged, warning.Exception);
        Assert.Equal(2, _door.Failed);
        Assert.Equal(["cnh/1/a.png", "cnh/1/b.png"], await StoredAsync());
    }

    [Fact]
    public void The_product_waits_five_seconds_for_each_of_two_tries_and_twelve_for_a_whole_reading()
    {
        var options = _api.OnHost(services => services.GetRequiredService<BlobClientOptions>());

        Assert.Equal((TimeSpan.FromSeconds(5), 1), (options.Retry.NetworkTimeout, options.Retry.MaxRetries));
        Assert.Equal(TimeSpan.FromSeconds(12), BlobStorageService.LimitOfARead(options));
    }
}
