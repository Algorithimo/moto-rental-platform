using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// How many requests a client may send and how large they may be (#161). The suite runs with the rate limiter off;
/// the tests of the limiter use a host of their own with a low limit. The size limits are the versioned ones.
/// </summary>
[Collection(ApiCollection.Name)]
public class RequestLimitTests(ApiFixture api) : IAsyncLifetime
{
    private const int MaxJsonBodyBytes = 65536;
    private const int MaxPhotoBytes = 5 * 1024 * 1024;

    /// <summary>An endpoint that reads nothing from the database.</summary>
    private const string Plans = "/api/rentals/plans";

    private static readonly string StorageFolder = Path.Combine(Directory.GetCurrentDirectory(), "temp-storage");

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private WebApplicationFactory<Program> LimitedHost(int permits, int windowSeconds = 60) =>
        api.NewHost(b =>
        {
            b.UseSetting("RateLimit:PermitsPerMinute", permits.ToString());
            b.UseSetting("RateLimit:WindowSeconds", windowSeconds.ToString());
        });

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string? forwardedFor = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (forwardedFor is not null) request.Headers.Add("X-Forwarded-For", forwardedFor);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, string path, string? forwardedFor = null)
    {
        using var answer = await GetAsync(client, path, forwardedFor);
        return answer.StatusCode;
    }

    private static async Task AssertFailureEnvelopeAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.NotEmpty(body.GetProperty("errors").EnumerateArray());
    }

    [Fact]
    public async Task A_client_under_the_limit_is_served()
    {
        await using var host = LimitedHost(permits: 3);
        using var client = host.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Plans));
        }
    }

    [Fact]
    public async Task A_client_over_the_limit_is_answered_429_with_Retry_After_and_is_served_again_after_the_window()
    {
        const int windowSeconds = 5;
        await using var host = LimitedHost(permits: 3, windowSeconds);
        using var client = host.CreateClient();
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Plans));
        }

        using var refused = await GetAsync(client, Plans);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        var retryAfter = refused.Headers.RetryAfter?.Delta;
        Assert.NotNull(retryAfter);
        Assert.InRange(retryAfter.Value.TotalSeconds, 1, windowSeconds);
        await AssertFailureEnvelopeAsync(refused);
        await Eventually.TrueAsync(async () => await StatusAsync(client, Plans) == HttpStatusCode.OK, "served again after the window");
    }

    [Fact]
    public async Task Two_clients_do_not_share_a_limit_and_the_rightmost_forwarded_address_is_the_client()
    {
        await using var host = LimitedHost(permits: 2);
        using var client = host.CreateClient();
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Plans, "203.0.113.1"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(client, Plans, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Plans, "203.0.113.2"));
        // what a client writes on the left of the header does not change who it is
        Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(client, Plans, "198.51.100.9, 203.0.113.1"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Plans, "203.0.113.1, 203.0.113.3"));
    }

    [Fact]
    public async Task The_health_endpoints_are_never_limited()
    {
        await using var host = LimitedHost(permits: 2);
        using var client = host.CreateClient();

        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/health"));
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/health/ready"));
        }

        // nor do they spend the limit of the client
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Plans));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Plans));
        Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(client, Plans));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/health"));
    }

    private static string MotorcycleOf(int bytes)
    {
        const string start = """{"identifier":"MOTO-BIG","year":2030,"plate":"ABC1D23","model":" """;
        const string end = "\"}";
        return start + new string('a', bytes - start.Length - end.Length) + end;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_json_body_over_the_limit_is_answered_413_and_nothing_is_stored(bool lengthDeclared)
    {
        using var content = new StringContent(MotorcycleOf(MaxJsonBodyBytes + 1), Encoding.UTF8, "application/json");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/motorcycles")
        {
            Content = lengthDeclared ? content : new ChunkedContent(content),
        };

        using var response = await api.Client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        await AssertFailureEnvelopeAsync(response);
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
    }

    [Fact]
    public async Task A_json_body_with_no_declared_length_and_under_the_limit_is_read_as_usual()
    {
        using var content = new StringContent(
            """{"identifier":"MOTO-001","year":2030,"model":"Model A","plate":"ABC1D23"}""", Encoding.UTF8, "application/json");

        using var response = await api.Client.PostAsync("/api/admin/motorcycles", new ChunkedContent(content), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
    }

    private async Task<HttpResponseMessage> UploadAsync(Guid driverId, int bytes, bool lengthDeclared = true)
    {
        var photo = new byte[bytes];
        new byte[] { 0x89, 0x50, 0x4E, 0x47 }.CopyTo(photo, 0);
        var file = new ByteArrayContent(photo);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var form = new MultipartFormDataContent { { file, "file", "photo.png" } };

        return await api.Client.PostAsync($"/api/drivers/{driverId}/cnh-image",
            lengthDeclared ? form : new ChunkedContent(form), TestContext.Current.CancellationToken);
    }

    /// <summary>Just over the limit (the envelope of the upload still fits) and far over it, with and without a declared length.</summary>
    [Theory]
    [InlineData(MaxPhotoBytes + 1, true)]
    [InlineData(MaxPhotoBytes + 1, false)]
    [InlineData(2 * MaxPhotoBytes, true)]
    [InlineData(2 * MaxPhotoBytes, false)]
    public async Task A_photo_over_the_limit_is_answered_413_and_nothing_is_stored(int bytes, bool lengthDeclared)
    {
        var driverId = (await api.Client.SignUpDriverAsync()).Id;
        var folderOfTheDriver = Path.Combine(StorageFolder, "cnh", driverId.ToString());

        using var response = await UploadAsync(driverId, bytes, lengthDeclared);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        await AssertFailureEnvelopeAsync(response);
        Assert.False(Directory.Exists(folderOfTheDriver), "no file was written");
        var driver = await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync());
        Assert.Null(driver.CNHImageUrl);
    }

    [Fact]
    public async Task A_photo_of_the_largest_size_is_accepted()
    {
        var driverId = (await api.Client.SignUpDriverAsync()).Id;
        var folderOfTheDriver = Path.Combine(StorageFolder, "cnh", driverId.ToString());
        try
        {
            using var response = await UploadAsync(driverId, MaxPhotoBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var file = Assert.Single(Directory.GetFiles(folderOfTheDriver));
            Assert.Equal(MaxPhotoBytes, new FileInfo(file).Length);
        }
        finally
        {
            if (Directory.Exists(folderOfTheDriver)) Directory.Delete(folderOfTheDriver, recursive: true);
        }
    }

    /// <summary>The same content sent without a Content-Length, as a client that streams would.</summary>
    private sealed class ChunkedContent : HttpContent
    {
        private readonly HttpContent _content;

        public ChunkedContent(HttpContent content)
        {
            _content = content;
            foreach (var header in content.Headers.Where(h => h.Key != "Content-Length"))
            {
                Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => _content.CopyToAsync(stream);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _content.Dispose();
            base.Dispose(disposing);
        }
    }
}
