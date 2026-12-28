using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MotorcycleRental.Infrastructure.Data;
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
    private const string Document = "/swagger/v1/swagger.json";
    private const string Page = "/swagger/index.html";

    private static readonly string StorageFolder = Path.Combine(Directory.GetCurrentDirectory(), "temp-storage");

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private WebApplicationFactory<Program> LimitedHost(int permits, int windowSeconds = 60, Action<IWebHostBuilder>? configure = null) =>
        api.NewHost(b =>
        {
            b.UseSetting("RateLimit:PermitsPerMinute", permits.ToString());
            b.UseSetting("RateLimit:WindowSeconds", windowSeconds.ToString());
            configure?.Invoke(b);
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

    private static async Task AssertTooManyAsync(HttpResponseMessage refused, int windowSeconds = 60)
    {
        var retryAfter = refused.Headers.RetryAfter?.Delta;
        Assert.NotNull(retryAfter);
        Assert.InRange(retryAfter.Value.TotalSeconds, 1, windowSeconds);
        (await Answer.FromAsync(refused)).AssertProblem(HttpStatusCode.TooManyRequests, $"Too many requests. Try again in {retryAfter.Value.TotalSeconds} seconds");
    }

    /// <summary>
    /// Ten requests of one client sent together against a limit of three: three are served, and what they ask is asked
    /// three times. Returns the bodies of the ones served.
    /// </summary>
    private static async Task<string[]> ThreeOfTenServedAsync(HttpClient client, string path, string address, Func<int> asked)
    {
        var answers = await Together.RunAsync(Enumerable.Range(0, 10)
            .Select(_ => (Func<Task<HttpResponseMessage>>)(() => GetAsync(client, path, address))));

        var served = answers.Where(a => a.StatusCode == HttpStatusCode.OK).ToList();
        Assert.Equal((3, 7, 3),
            (served.Count, answers.Count(a => a.StatusCode == HttpStatusCode.TooManyRequests), asked()));
        foreach (var refused in answers.Except(served)) await AssertTooManyAsync(refused);
        return await Task.WhenAll(served.Select(a => a.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_readiness_is_asked_only_as_many_times_as_the_limit_allows_and_the_rest_is_answered_429()
    {
        // one more check of the readiness that only counts: each run of it asks the database once, and the broker once
        var runs = 0;
        await using var host = LimitedHost(permits: 3, configure: b => b.ConfigureTestServices(services =>
            services.AddHealthChecks().AddCheck("counted", () =>
            {
                Interlocked.Increment(ref runs);
                return HealthCheckResult.Healthy();
            }, tags: ["ready"])));
        using var client = host.CreateClient();

        var served = await ThreeOfTenServedAsync(client, "/health/ready", "203.0.113.1", () => runs);

        Assert.Equal(["Healthy", "Healthy", "Healthy"], served);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/health/ready", "203.0.113.2"));
    }

    [Fact]
    public async Task The_state_of_the_outbox_is_read_only_as_many_times_as_the_limit_allows_and_the_rest_is_answered_429()
    {
        var trips = new DatabaseTrips();
        await using var host = LimitedHost(permits: 3, configure: b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(trips.Interceptors))));
        using var client = host.CreateClient();
        trips.Take();
        IReadOnlyList<string> reads = [];

        var served = await ThreeOfTenServedAsync(client, "/health/outbox", "203.0.113.1", () => (reads = trips.Take()).Count);

        const string nothingWaits = """{"waiting":0,"oldestAgeSeconds":0,"oldestAttempts":0}""";
        Assert.Equal([nothingWaits, nothingWaits, nothingWaits], served);
        Assert.Equal(Enumerable.Repeat("SELECT OutboxMessages", 3), reads);
    }

    [Fact]
    public async Task The_document_and_its_page_are_refused_past_the_limit_with_Retry_After()
    {
        await using var host = LimitedHost(permits: 3, configure: b => b.UseSetting("Swagger:Enabled", "true"));
        using var client = host.CreateClient();
        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Document));

        foreach (var path in new[] { Document, Page, "/swagger/swagger-ui.css" })
        {
            using var refused = await GetAsync(client, path);
            await AssertTooManyAsync(refused);
        }
    }

    [Fact]
    public async Task Only_health_is_outside_the_limit_so_no_endpoint_outside_it_reads_a_body()
    {
        await using var host = LimitedHost(permits: 3);
        using var client = host.CreateClient();

        var outside = host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(e => e.Metadata.GetMetadata<DisableRateLimitingAttribute>() is not null)
            .Select(e => ((RouteEndpoint)e).RoutePattern.RawText);

        Assert.True(outside.SequenceEqual(["/health"]),
            "An endpoint outside the limit of requests is outside the limit of size too: it must not read a body. Outside now: " + string.Join(", ", outside));
    }

    [Theory]
    [InlineData("/health/ready")]
    [InlineData("/health/outbox")]
    [InlineData("/no-such-address")]
    public async Task A_body_over_the_limit_is_refused_by_the_other_health_addresses_and_where_there_is_nothing(string path)
    {
        using var content = new ByteArrayContent(new byte[MaxJsonBodyBytes + 1]);

        using var answer = await api.Client.PostAsync(path, content, TestContext.Current.CancellationToken);

        (await Answer.FromAsync(answer)).AssertProblem(HttpStatusCode.RequestEntityTooLarge, "The request body is too large");
    }

    [Fact]
    public async Task The_document_the_page_and_the_other_addresses_spend_one_limit()
    {
        await using var host = LimitedHost(permits: 3, configure: b => b.UseSetting("Swagger:Enabled", "true"));
        using var client = host.CreateClient();

        foreach (var path in new[] { Document, Page, Plans }) Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, path, "203.0.113.1"));
        foreach (var path in new[] { Document, Page, Plans }) Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(client, path, "203.0.113.1"));

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Page, "203.0.113.2"));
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

        await AssertTooManyAsync(refused, windowSeconds);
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
    public async Task Health_is_never_limited_and_spends_no_limit()
    {
        await using var host = LimitedHost(permits: 2);
        using var client = host.CreateClient();

        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/health"));
        }

        // nor does it spend the limit of the client
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Plans));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, Plans));
        Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(client, Plans));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, "/health"));
    }

    [Fact]
    public async Task The_readiness_and_the_state_of_the_outbox_spend_the_limit_the_other_endpoints_spend()
    {
        await using var host = LimitedHost(permits: 3);
        using var client = host.CreateClient();
        string[] paths = ["/health/ready", "/health/outbox", Plans];

        foreach (var path in paths) Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, path));
        foreach (var path in paths) Assert.Equal(HttpStatusCode.TooManyRequests, await StatusAsync(client, path));
    }

    [Theory]
    [InlineData("/health/ready", "database")]
    [InlineData("/health/outbox", "database")]
    [InlineData("/health/ready", "broker")]
    public async Task When_what_it_asks_does_not_answer_an_address_answers_503_under_the_limit_and_429_over_it(string path, string down)
    {
        await using var host = LimitedHost(permits: 2, configure: b =>
        {
            // a port where nothing listens; the short timeout keeps the test fast
            if (down == "database")
            {
                b.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2");
            }
            else
            {
                b.UseSetting("Messaging:Provider", "RabbitMQ");
                b.UseSetting("RabbitMQ:HostName", "127.0.0.1");
                b.UseSetting("RabbitMQ:Port", "1");
            }
        });
        using var client = host.CreateClient();

        for (var i = 0; i < 2; i++)
        {
            using var unhealthy = await GetAsync(client, path);
            Assert.Equal((HttpStatusCode.ServiceUnavailable, "Unhealthy"),
                (unhealthy.StatusCode, await unhealthy.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
        }

        using var refused = await GetAsync(client, path);
        await AssertTooManyAsync(refused);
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

        (await Answer.FromAsync(response)).AssertProblem(HttpStatusCode.RequestEntityTooLarge, "The request body is too large");
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
    }

    [Fact]
    public async Task A_json_body_with_no_declared_length_and_under_the_limit_is_read_as_usual()
    {
        using var content = new StringContent(
            """{"identifier":"MOTO-001","year":2030,"model":"Model A","plate":"ABC1D23"}""", Encoding.UTF8, "application/json");

        using var response = await api.Client.PostAsync("/api/admin/motorcycles", new ChunkedContent(content), TestContext.Current.CancellationToken);

        (await Answer.FromAsync(response)).AssertCreated();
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

        (await Answer.FromAsync(response)).AssertProblem(HttpStatusCode.RequestEntityTooLarge,
            bytes == MaxPhotoBytes + 1 ? $"The photo is larger than {MaxPhotoBytes} bytes" : "The request body is too large");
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
    internal sealed class ChunkedContent : HttpContent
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
