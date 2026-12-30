using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The licence photo sent through the API (#24). A photo is in two places, the database and the container, so each test
/// asks both. The failures are of a host of their own: a door under its client of the storage, or an interceptor of its
/// database.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class LicencePhotoUploadTests(ApiFixture api) : IAsyncLifetime
{
    private const string DriverChanged = "The driver was changed or deleted by another request. Read it again and repeat the operation";
    private const string Failed = "An error occurred while processing your request";
    private const string NoPhoto = "The photo of your driving licence was not received. Send it before renting";

    private readonly StorageDoor _door = new();
    private readonly RecordedLog _log = new();

    public async ValueTask InitializeAsync()
    {
        await api.ResetAsync();
        await api.EmptyStorageAsync();
    }

    public ValueTask DisposeAsync()
    {
        _door.Dispose();
        return ValueTask.CompletedTask;
    }

    private static async Task<Answer> SendAsync(HttpClient client, Guid driver, byte[] content, string name = "cnh.png", CancellationToken? giveUp = null)
    {
        using var file = new ByteArrayContent(content);
        // never believed: the format says what the file is
        file.Headers.ContentType = new MediaTypeHeaderValue("text/html");
        using var form = new MultipartFormDataContent { { file, "file", name } };
        return await Answer.FromAsync(await client.PostAsync($"/api/drivers/{driver}/cnh-image", form, giveUp ?? TestContext.Current.CancellationToken));
    }

    private static async Task SendAcceptedAsync(HttpClient client, Guid driver, byte[] content, string name = "cnh.png")
    {
        var answer = await SendAsync(client, driver, content, name);
        Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
        Assert.Equal($"/api/drivers/{driver}/cnh-image", answer.Data.GetProperty("cnhImageUrl").GetString());
    }

    private Task<string?> ReferenceAsync(Guid driver) =>
        api.OnDatabaseAsync(db => db.Drivers.Where(d => d.Id == driver).Select(d => d.CNHImageUrl).SingleAsync());

    /// <summary>The driver has this photo, and the container has it and no other of the driver.</summary>
    private async Task AssertOnlyPhotoAsync(Guid driver, byte[] content)
    {
        var name = (await ReferenceAsync(driver))!;
        Assert.Equal([name], await api.PhotosOfAsync(driver));
        Assert.Equal(content, await ContentAsync(name));
    }

    private async Task<byte[]> ContentAsync(string name) =>
        (await api.Photos.GetBlobClient(name).DownloadContentAsync(TestContext.Current.CancellationToken)).Value.Content.ToArray();

    private WebApplicationFactory<Program> Host(IInterceptor? interceptor = null, Action<IWebHostBuilder>? configure = null) => api.NewHost(b =>
    {
        b.ConfigureTestServices(services =>
        {
            services.RemoveAll<BlobClientOptions>();
            services.AddSingleton(_door.Options(TimeSpan.FromSeconds(0.5)));
            services.AddSingleton<ILoggerFactory>(_log);
            if (interceptor is not null) services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(interceptor));
        });
        configure?.Invoke(b);
    });

    private async Task<Guid> DriverWithAsync(byte[]? photo = null)
    {
        var driver = (await api.Client.SignUpDriverAsync()).Id;
        if (photo is not null) await SendAcceptedAsync(api.Client, driver, photo, photo.SequenceEqual(Photos.Bmp) ? "cnh.bmp" : "cnh.png");
        return driver;
    }

    private IEnumerable<RecordedLog.Entry> Warnings => _log.Entries.Where(e => e.Level == LogLevel.Warning && e.Category.EndsWith("BlobStorageService", StringComparison.Ordinal));

    // Sending a photo

    [Theory]
    [InlineData("cnh.png", "image/png")]
    [InlineData("cnh.bmp", "image/bmp")]
    [InlineData("cnh.jpg", "image/jpeg")]
    [InlineData("cnh.jpeg", "image/jpeg")]
    public async Task A_photo_of_each_format_is_stored_in_the_container_and_the_database_keeps_only_its_name(string name, string mediaType)
    {
        var content = mediaType switch { "image/png" => Photos.Png, "image/bmp" => Photos.Bmp, _ => Photos.Jpeg };
        var driver = await DriverWithAsync();
        Task<string> OtherColumnsAsync() => api.OnDatabaseAsync(db => db.Database
            .SqlQuery<string>($"""SELECT (to_jsonb(d) - 'CNHImageUrl' - 'UpdatedAt')::text AS "Value" FROM "Drivers" d""").SingleAsync());
        var before = await OtherColumnsAsync();

        var answer = await SendAsync(api.Client, driver, content, name);

        Assert.True(answer.Status == HttpStatusCode.OK, answer.ToString());
        Assert.Equal((driver, "Driver One", "12345678000195", "12345678901", "A", $"/api/drivers/{driver}/cnh-image"),
            (answer.Id, answer.Data.GetProperty("name").GetString(), answer.Data.GetProperty("cnpj").GetString(),
            answer.Data.GetProperty("cnhNumber").GetString(), answer.Data.GetProperty("cnhType").GetString(), answer.Data.GetProperty("cnhImageUrl").GetString()));
        await AssertOnlyPhotoAsync(driver, content);
        var reference = (await ReferenceAsync(driver))!;
        Assert.Matches($"^cnh/{driver}/[0-9a-f]{{32}}\\{Path.GetExtension(name)}$", reference);
        Assert.Equal(before, await OtherColumnsAsync());
        var stored = await api.Photos.GetBlobClient(reference).GetPropertiesAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(mediaType, stored.Value.ContentType);
    }

    [Theory]
    [InlineData("../../../../escaped.png")]
    [InlineData("/tmp/x.png")]
    [InlineData(@"C:\x.png")]
    [InlineData(@"..\..\x.png")]
    public async Task A_name_with_path_segments_stays_in_the_folder_of_the_driver(string sentName)
    {
        var driver = await DriverWithAsync();

        await SendAcceptedAsync(api.Client, driver, Photos.Png, sentName);

        Assert.Matches($"^cnh/{driver}/[0-9a-f]{{32}}\\.png$", Assert.Single(await api.PhotosOfAsync()));
    }

    [Theory]
    [InlineData("cnh.gif", "GIF89a, and the rest of an image")]
    [InlineData("cnh", "a name with no extension")]
    [InlineData("cnh.png", "only text, and nothing of a photo")]
    [InlineData("cnh.png", "JPEG")]
    [InlineData("cnh.bmp", "BM is how this text starts, and it is no photo")]
    [InlineData("cnh.png", "png")]
    public async Task A_content_that_is_not_of_the_format_of_the_name_is_refused_and_the_previous_photo_stays(string name, string content)
    {
        var driver = await DriverWithAsync(Photos.Bmp);

        var answer = await SendAsync(api.Client, driver, content == "JPEG" ? Photos.Jpeg : System.Text.Encoding.ASCII.GetBytes(content), name);

        answer.AssertInvalid("file", "Invalid image format. Only PNG, BMP and JPEG are allowed");
        await AssertOnlyPhotoAsync(driver, Photos.Bmp);
    }

    [Fact]
    public async Task A_photo_over_the_limit_does_not_touch_the_previous_one()
    {
        var driver = await DriverWithAsync(Photos.Bmp);

        (await SendAsync(api.Client, driver, new byte[5 * 1024 * 1024 + 1])).AssertProblem(HttpStatusCode.RequestEntityTooLarge, "The photo is larger than 5 MB");

        await AssertOnlyPhotoAsync(driver, Photos.Bmp);
    }

    // Taking the place of the previous photo

    [Fact]
    public async Task A_photo_sent_again_removes_the_previous_one_and_none_of_another_driver()
    {
        var driver = await DriverWithAsync(Photos.Png);
        var another = api.DriverNumber(2);
        var other = (await another.SignUpDriverAsync(cnpj: "11222333000181", cnhNumber: "10987654321")).Id;
        await SendAcceptedAsync(another, other, Photos.Jpeg, "cnh.jpg");

        await SendAcceptedAsync(api.Client, driver, Photos.Bmp, "cnh.bmp");
        await AssertOnlyPhotoAsync(driver, Photos.Bmp);

        // the client that got no answer sends the same again
        await SendAcceptedAsync(api.Client, driver, Photos.Bmp, "cnh.bmp");
        await AssertOnlyPhotoAsync(driver, Photos.Bmp);
        await AssertOnlyPhotoAsync(other, Photos.Jpeg);
    }

    // What the driver is told

    [Fact]
    public async Task The_registration_says_whether_the_photo_was_received()
    {
        var created = await api.Client.SignUpDriverAsync();
        var driver = created.Id;
        var admin = api.Person(2, roles: "admin");
        var identifier = created.Data.GetProperty("identifier").GetString();
        string[] readings = ["/api/drivers/me", $"/api/drivers/{driver}", $"/api/drivers/by-identifier/{identifier}"];
        async Task AssertReadingsAsync(bool received)
        {
            var address = received ? $"/api/drivers/{driver}/cnh-image" : null;
            foreach (var answer in new[]
            {
                await api.Client.ReadAsync(readings[0]), await api.Client.ReadAsync(readings[1]), await api.Client.ReadAsync(readings[2]),
                await admin.ReadAsync(readings[1]), await admin.ReadAsync(readings[2]),
            })
            {
                Assert.Equal(received, answer.Data.GetProperty("cnhImageReceived").GetBoolean());
                Assert.Equal(address, answer.Data.GetProperty("cnhImageUrl").GetString());
            }
        }

        Assert.False(created.Data.GetProperty("cnhImageReceived").GetBoolean());
        Assert.Null(created.Data.GetProperty("cnhImageUrl").GetString());
        await AssertReadingsAsync(received: false);

        var sent = await SendAsync(api.Client, driver, Photos.Png);

        Assert.True(sent.Data.GetProperty("cnhImageReceived").GetBoolean(), sent.ToString());
        await AssertReadingsAsync(received: true);
    }

    [Fact]
    public async Task A_photo_that_was_not_stored_does_not_let_the_driver_rent()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await DriverWithAsync();
        await using var host = Host();
        using var client = host.CreateClient();
        _door.Fail(StorageCall.Upload, StorageFailure.Refused);

        (await SendAsync(client, driver, Photos.Png)).AssertProblem(HttpStatusCode.InternalServerError, Failed);

        Assert.False((await api.Client.ReadAsync("/api/drivers/me")).Data.GetProperty("cnhImageReceived").GetBoolean());
        (await api.Client.RentAsync(motorcycle.Id)).AssertRefused(NoPhoto);
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
    }

    [Fact]
    public async Task A_photo_whose_answer_was_lost_lets_the_driver_rent()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await DriverWithAsync();
        var lost = new SaveOfAPhotoDrops(afterTheSave: true);
        await using var host = Host(lost);
        using var client = host.CreateClient();

        (await SendAsync(client, driver, Photos.Png)).AssertProblem(HttpStatusCode.InternalServerError, Failed);

        Assert.True(lost.Dropped, "The failure was not injected");
        Assert.True((await api.Client.ReadAsync("/api/drivers/me")).Data.GetProperty("cnhImageReceived").GetBoolean());
        (await api.Client.RentAsync(motorcycle.Id)).AssertCreated();
    }

    // Failures of the storage

    [Fact]
    public async Task With_the_storage_down_the_answer_is_500_and_the_driver_keeps_the_previous_photo()
    {
        var driver = await DriverWithAsync(Photos.Png);
        await using var host = Host();
        using var client = host.CreateClient();
        _door.Fail(StorageFailure.Refused);

        (await SendAsync(client, driver, Photos.Jpeg, "cnh.jpg")).AssertProblem(HttpStatusCode.InternalServerError, Failed);

        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Error && e.Exception is AggregateException);
        await AssertOnlyPhotoAsync(driver, Photos.Png);
    }

    [Fact]
    public async Task With_a_storage_that_never_answers_the_answer_is_500_and_nothing_of_the_database_was_held()
    {
        var driver = await DriverWithAsync(Photos.Png);
        await using var host = Host();
        using var client = host.CreateClient();
        _door.Fail(StorageCall.Upload, StorageFailure.Silent);

        var waiting = SendAsync(client, driver, Photos.Jpeg, "cnh.jpg");
        await Eventually.TrueAsync(() => Task.FromResult(_door.Calls.Contains(StorageCall.Upload)), "the upload was asked for");
        await SendAcceptedAsync(api.Client, driver, Photos.Bmp, "cnh.bmp");

        Assert.False(waiting.IsCompleted, "the other photo waited for this one");
        (await waiting).AssertProblem(HttpStatusCode.InternalServerError, Failed);
        Assert.Equal([StorageCall.List, StorageCall.Upload, StorageCall.Upload], _door.Calls);
        await AssertOnlyPhotoAsync(driver, Photos.Bmp);
    }

    [Fact]
    public async Task An_upload_that_fails_after_the_photo_was_stored_leaves_the_reference_and_the_next_photo_cleans()
    {
        var driver = await DriverWithAsync(Photos.Png);
        var reference = await ReferenceAsync(driver);
        await using var host = Host();
        using var client = host.CreateClient();
        _door.Fail(StorageCall.Upload, StorageFailure.AnswerLost);

        (await SendAsync(client, driver, Photos.Jpeg, "cnh.jpg")).AssertProblem(HttpStatusCode.InternalServerError, Failed);

        Assert.Equal(reference, await ReferenceAsync(driver));
        Assert.Equal(2, (await api.PhotosOfAsync(driver)).Count);
        _door.Open();
        await SendAcceptedAsync(client, driver, Photos.Bmp, "cnh.bmp");
        await AssertOnlyPhotoAsync(driver, Photos.Bmp);
    }

    [Fact]
    public async Task An_upload_whose_answer_is_lost_once_is_stored_once()
    {
        var driver = await DriverWithAsync();
        await using var host = Host();
        using var client = host.CreateClient();
        _door.Fail(StorageCall.Upload, StorageFailure.AnswerLost, times: 1);

        await SendAcceptedAsync(client, driver, Photos.Png);

        Assert.Equal(1, _door.Failed);
        await AssertOnlyPhotoAsync(driver, Photos.Png);
    }

    [Theory]
    [InlineData(StorageFailure.Refused)]
    [InlineData(StorageFailure.Silent)]
    public async Task A_removal_that_fails_does_not_refuse_the_photo_and_the_next_one_cleans(StorageFailure failure)
    {
        var driver = await DriverWithAsync(Photos.Png);
        var previous = (await ReferenceAsync(driver))!;
        await using var host = Host();
        using var client = host.CreateClient();
        _door.Fail(StorageCall.Remove, failure);

        await SendAcceptedAsync(client, driver, Photos.Bmp, "cnh.bmp");

        var reference = (await ReferenceAsync(driver))!;
        Assert.Equal(Photos.Bmp, await ContentAsync(reference));
        Assert.Equal(new[] { previous, reference }.Order(StringComparer.Ordinal), (await api.PhotosOfAsync(driver)).Order(StringComparer.Ordinal));
        Assert.Single(Warnings);

        _door.Open();
        await SendAcceptedAsync(client, driver, Photos.Jpeg, "cnh.jpg");
        await AssertOnlyPhotoAsync(driver, Photos.Jpeg);
    }

    [Fact]
    public async Task A_previous_photo_that_somebody_removed_meanwhile_is_no_failure()
    {
        var driver = await DriverWithAsync(Photos.Png);
        var other = new AnotherRequestBeforeTheSave(async () =>
            await api.Photos.DeleteBlobAsync(await ReferenceAsync(driver), cancellationToken: TestContext.Current.CancellationToken));
        await using var host = Host(other);
        using var client = host.CreateClient();

        await SendAcceptedAsync(client, driver, Photos.Bmp, "cnh.bmp");

        Assert.True(other.Played, "The photo was not removed by somebody else");
        Assert.Contains(StorageCall.Remove, _door.Calls);
        Assert.Empty(Warnings);
        await AssertOnlyPhotoAsync(driver, Photos.Bmp);
    }

    [Fact]
    public async Task With_the_storage_down_the_rest_of_the_API_starts_and_answers_as_before()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        (await api.Client.SignUpWithPhotoAsync()).AssertCreated();
        _door.Fail(StorageFailure.Refused);
        await using var host = Host();
        using var client = host.CreateClient();

        (await client.RentAsync(motorcycle.Id)).AssertCreated();
        using var ready = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Empty(_door.Calls);
    }

    // Failures of the save

    [Fact]
    public async Task A_photo_saved_after_another_of_the_same_driver_is_refused_and_removes_only_itself()
    {
        var driver = await DriverWithAsync(Photos.Png);
        var other = new AnotherRequestBeforeTheSave(() => SendAcceptedAsync(api.Client, driver, Photos.Bmp, "cnh.bmp"));
        await using var host = Host(other);
        using var client = host.CreateClient();

        (await SendAsync(client, driver, Photos.Jpeg, "cnh.jpg")).AssertRefused(DriverChanged);

        Assert.True(other.Played, "The other photo was not sent");
        await AssertOnlyPhotoAsync(driver, Photos.Bmp);
        await SendAcceptedAsync(client, driver, Photos.Jpeg, "cnh.jpg");
        await AssertOnlyPhotoAsync(driver, Photos.Jpeg);
    }

    [Fact]
    public async Task A_refused_photo_whose_removal_fails_is_still_answered_409_and_the_next_photo_cleans()
    {
        var driver = await DriverWithAsync(Photos.Png);
        // not another photo, which would remove this one with the previous
        var other = new AnotherRequestBeforeTheSave(() => api.OnDatabaseAsync(db => db.Drivers.ExecuteUpdateAsync(set => set.SetProperty(d => d.Name, "Changed"))));
        await using var host = Host(other);
        using var client = host.CreateClient();
        _door.Fail(StorageCall.Remove, StorageFailure.Refused);

        (await SendAsync(client, driver, Photos.Jpeg, "cnh.jpg")).AssertRefused(DriverChanged);

        Assert.Single(Warnings);
        Assert.Equal(2, (await api.PhotosOfAsync(driver)).Count);
        _door.Open();
        await SendAcceptedAsync(client, driver, Photos.Jpeg, "cnh.jpg");
        await AssertOnlyPhotoAsync(driver, Photos.Jpeg);
    }

    [Fact]
    public async Task A_photo_of_a_driver_removed_meanwhile_is_refused_and_removes_itself()
    {
        var driver = await DriverWithAsync();
        var other = new AnotherRequestBeforeTheSave(() => api.OnDatabaseAsync(db => db.Drivers.ExecuteDeleteAsync()));
        await using var host = Host(other);
        using var client = host.CreateClient();

        (await SendAsync(client, driver, Photos.Png)).AssertRefused(DriverChanged);

        Assert.True(other.Played, "The driver was not removed");
        Assert.Empty(await api.PhotosOfAsync(driver));
    }

    /// <summary>The API cannot tell the two cases apart, so it removes nothing in both, and the next photo cleans.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_save_whose_connection_drops_is_answered_500_and_the_reference_points_to_a_photo_that_exists(bool saved)
    {
        var driver = await DriverWithAsync(Photos.Png);
        var dropped = new SaveOfAPhotoDrops(saved);
        await using var host = Host(dropped);
        using var client = host.CreateClient();

        (await SendAsync(client, driver, Photos.Bmp, "cnh.bmp")).AssertProblem(HttpStatusCode.InternalServerError, Failed);

        Assert.True(dropped.Dropped, "The failure was not injected");
        Assert.Equal(saved ? Photos.Bmp : Photos.Png, await ContentAsync((await ReferenceAsync(driver))!));
        Assert.Equal(2, (await api.PhotosOfAsync(driver)).Count);
        await SendAcceptedAsync(client, driver, Photos.Jpeg, "cnh.jpg");
        await AssertOnlyPhotoAsync(driver, Photos.Jpeg);
    }

    [Fact]
    public async Task A_save_that_waits_too_long_for_a_row_somebody_holds_is_answered_500_and_the_reference_stays()
    {
        var driver = await DriverWithAsync(Photos.Png);
        var reference = await ReferenceAsync(driver);
        await using var host = Host(configure: b => b.UseSetting("ConnectionStrings:DefaultConnection", $"{api.ConnectionString};Command Timeout=1"));
        using var client = host.CreateClient();

        await using (await HeldTransaction.StartAsync(api, db => db.Drivers.ExecuteUpdateAsync(set => set.SetProperty(d => d.Name, "Held"))))
        {
            (await SendAsync(client, driver, Photos.Bmp, "cnh.bmp")).AssertProblem(HttpStatusCode.InternalServerError, Failed);
        }

        Assert.Equal(reference, await ReferenceAsync(driver));
    }

    // The client

    /// <summary>On the real web server, because the one in memory does not see a client leave before the operation ends.</summary>
    [Fact]
    public async Task A_client_that_leaves_after_sending_the_photo_does_not_stop_it()
    {
        var driver = await DriverWithAsync(Photos.Png);
        using var gone = new ManualResetEventSlim();
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var goOn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _door.Before = call =>
        {
            if (call != StorageCall.List) return Task.CompletedTask;
            reached.TrySetResult();
            return goOn.Task;
        };
        await using var host = Host(configure: b => b.ConfigureTestServices(services =>
            services.AddSingleton<IStartupFilter>(new IdempotencyTests.SeesTheClientLeave(gone)))).OnTheWebServer();
        using var client = host.CreateClient();
        using var giveUp = new CancellationTokenSource();

        var lost = SendAsync(client, driver, Photos.Bmp, "cnh.bmp", giveUp.Token);
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        await giveUp.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => lost);
        await Task.Run(() => Assert.True(gone.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken), "the server saw the client leave"), TestContext.Current.CancellationToken);
        goOn.SetResult();

        await Eventually.TrueAsync(async () => await api.PhotosOfAsync(driver) is [var only] && only.EndsWith(".bmp", StringComparison.Ordinal), "the photo is stored and the previous one is gone");
        await AssertOnlyPhotoAsync(driver, Photos.Bmp);
    }

    /// <summary>
    /// Fails the first save of a photo as a connection that dropped: before the database had the command, or after it did
    /// the work. The save is one command and opens no transaction, so there is no commit whose answer could be lost.
    /// </summary>
    private sealed class SaveOfAPhotoDrops(bool afterTheSave) : DbCommandInterceptor
    {
        public bool Dropped { get; private set; }

        private bool IsTheSave(DbCommand command) => !Dropped && command.CommandText.Contains("UPDATE \"Drivers\"", StringComparison.Ordinal);

        private NpgsqlException Drop()
        {
            Dropped = true;
            return new NpgsqlException("The connection was dropped", new TimeoutException("No answer in time"));
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
            !afterTheSave && IsTheSave(command) ? throw Drop() : ValueTask.FromResult(result);

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (!afterTheSave || !IsTheSave(command)) return result;

            await result.DisposeAsync();
            throw Drop();
        }
    }
}
