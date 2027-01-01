using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using MotorcycleRental.Api.Middleware;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

[Collection(ApiCollection.Name)]
public class RequestLogTests(ApiFixture api)
{
    [Fact]
    public async Task The_log_of_a_request_that_failed_has_the_status_the_client_received()
    {
        var log = new RecordingLogger();
        await using var host = api.NewHost(b => b
            .UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2")
            .ConfigureTestServices(services => services.AddSingleton<ILogger<RequestLoggingMiddleware>>(log)));
        using var client = host.CreateClient();

        using var response = await client.GetAsync("/api/admin/motorcycles", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Status: 500", Assert.Single(log.Lines, line => line.StartsWith("Request completed", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Requests_refused_by_the_limit_do_not_write_an_entry_each_and_the_log_tells_the_limit_was_reached()
    {
        var log = new RecordingLogger();
        await using var host = LoggedHost(log, permits: 3);
        using var client = host.CreateClient();

        var answers = (await Together.RunAsync(Enumerable.Range(0, 10)
            .Select(_ => (Func<Task<(HttpStatusCode Status, string Id)>>)(() => GetAsync(client, Plans, "203.0.113.1"))))).ToList();
        answers.Add(await GetAsync(client, Plans, "203.0.113.2"));

        var served = answers.Where(a => a.Status == HttpStatusCode.OK).ToList();
        var refused = answers.Where(a => a.Status == HttpStatusCode.TooManyRequests).ToList();
        Assert.Equal((4, 7), (served.Count, refused.Count));
        await Eventually.TrueAsync(() => Task.FromResult(log.Lines.Count >= 5
            && served.All(a => log.Lines.Any(line => line.Contains(a.Id)))), "the entries are written");

        var lines = log.Lines.ToList();
        Assert.Equal(5, lines.Count);
        Assert.Equal(4, lines.Count(line => line.StartsWith("Request completed", StringComparison.Ordinal) && line.Contains("Status: 200")));
        var warning = Assert.Single(lines, line => line.StartsWith("Limit of requests reached", StringComparison.Ordinal));
        Assert.Contains(refused, a => warning.Contains(a.Id));
    }

    [Fact]
    public async Task Refused_preflights_write_one_warning_and_not_an_entry_each()
    {
        var log = new RecordingLogger();
        await using var host = LoggedHost(log, permits: 3);
        using var client = host.CreateClient();

        var answers = await Together.RunAsync(Enumerable.Range(0, 10)
            .Select(_ => (Func<Task<HttpStatusCode>>)(async () =>
            {
                using var request = new HttpRequestMessage(HttpMethod.Options, Plans);
                request.Headers.Add("Origin", "https://app.example");
                request.Headers.Add("Access-Control-Request-Method", "GET");
                using var answer = await client.SendAsync(request, TestContext.Current.CancellationToken);
                return answer.StatusCode;
            })));
        var last = await GetAsync(client, Plans, "203.0.113.2");

        Assert.Equal((3, 7), (answers.Count(s => s == HttpStatusCode.NoContent), answers.Count(s => s == HttpStatusCode.TooManyRequests)));
        await Eventually.TrueAsync(() => Task.FromResult(log.Lines.Count >= 5 && log.Lines.Any(line => line.Contains(last.Id))), "the entries are written");
        Assert.Equal(5, log.Lines.Count);
        Assert.Equal(3, log.Lines.Count(line => line.StartsWith("Request completed: OPTIONS", StringComparison.Ordinal)));
        Assert.Single(log.Lines, line => line.StartsWith("Limit of requests reached: OPTIONS", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_health_that_answers_200_writes_no_entry()
    {
        var log = new RecordingLogger();
        await using var host = LoggedHost(log);
        using var client = host.CreateClient();

        foreach (var path in new[] { "/health", "/health/", "/HEALTH" })
        {
            Assert.Equal(HttpStatusCode.OK, (await GetAsync(client, path)).Status);
        }
        var last = await GetAsync(client, Plans);

        await Eventually.TrueAsync(() => Task.FromResult(log.Lines.Any(line => line.Contains(last.Id))), "the entry is written");
        Assert.Contains(Plans, Assert.Single(log.Lines));
    }

    [Fact]
    public async Task A_client_that_left_before_the_limiter_ran_writes_no_entry_of_its_own()
    {
        var log = new RecordingLogger();
        await using var host = LoggedHost(log, permits: 1, b => b.ConfigureTestServices(services =>
            services.AddSingleton<IStartupFilter, DropsTheConnectionWhenAsked>()));
        host.OnTheWebServer();
        using var client = host.CreateClient();
        var served = await GetAsync(client, Plans, "203.0.113.1");

        for (var i = 0; i < 3; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Plans);
            request.Headers.Add("X-Forwarded-For", "203.0.113.1");
            request.Headers.Add(DropsTheConnectionWhenAsked.Header, "yes");
            await Assert.ThrowsAsync<HttpRequestException>(() => client.SendAsync(request, TestContext.Current.CancellationToken));
        }
        var last = await GetAsync(client, Plans, "203.0.113.2");

        await Eventually.TrueAsync(() => Task.FromResult(log.Lines.Count >= 3
            && log.Lines.Any(line => line.Contains(served.Id)) && log.Lines.Any(line => line.Contains(last.Id))), "the entries are written");
        Assert.Equal(3, log.Lines.Count);
        Assert.Single(log.Lines, line => line.StartsWith("Limit of requests reached", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_client_that_left_while_it_was_served_is_written_as_served()
    {
        var log = new RecordingLogger();
        await using var host = LoggedHost(log, permits: 5, b => b.ConfigureTestServices(services =>
            services.Configure<MvcOptions>(options => options.Filters.Add(new DropsTheConnectionDuringTheAction()))));
        host.OnTheWebServer();
        using var client = host.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, Plans);
        request.Headers.Add(DropsTheConnectionWhenAsked.Header, "yes");
        await Assert.ThrowsAsync<HttpRequestException>(() => client.SendAsync(request, TestContext.Current.CancellationToken));

        await Eventually.TrueAsync(() => Task.FromResult(!log.Lines.IsEmpty), "the entry is written");
        var line = Assert.Single(log.Lines);
        Assert.StartsWith("Request completed", line);
        Assert.Contains("Status: 200", line);
    }

    [Fact]
    public async Task Every_answer_has_the_identifier_of_the_request_and_the_time_header()
    {
        await using var host = LoggedHost(new RecordingLogger(), permits: 2, b =>
            b.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2"));
        using var client = host.CreateClient();

        foreach (var (path, status) in new[]
        {
            ("/health", HttpStatusCode.OK),
            (Plans, HttpStatusCode.OK),
            ("/api/admin/motorcycles", HttpStatusCode.InternalServerError),
            (Plans, HttpStatusCode.TooManyRequests),
        })
        {
            using var answer = await client.GetAsync(path, TestContext.Current.CancellationToken);

            Assert.Equal(status, answer.StatusCode);
            Assert.Single(answer.Headers.GetValues("X-Request-ID"));
            Assert.Single(answer.Headers.GetValues("Server-Timing"));
            Assert.Equal(status == HttpStatusCode.TooManyRequests, answer.Headers.RetryAfter is not null);
        }
    }

    [Fact]
    public async Task One_identifier_is_in_the_header_in_the_entry_and_in_the_refusal()
    {
        var log = new RecordingLogger();
        await using var host = LoggedHost(log);
        using var client = host.CreateClient();

        using var response = await client.GetAsync("/api/nothing-here", TestContext.Current.CancellationToken);

        var id = Assert.Single(response.Headers.GetValues("X-Request-ID"));
        var answer = await Answer.FromAsync(response);
        answer.AssertNotFound("There is nothing at this address");
        Assert.Matches("^[0-9a-f]{32}$", id);
        Assert.Equal(id, answer.Body.GetProperty("traceId").GetString());
        await Eventually.TrueAsync(() => Task.FromResult(!log.Lines.IsEmpty), "the entry is written");
        Assert.EndsWith($" - TraceId: {id}", Assert.Single(log.Lines));
    }

    // With the telemetry on, a second library reads the header of the trace
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_identifier_sent_by_a_client_is_not_taken(bool withTelemetry)
    {
        await using var receiver = await Receiver.StartAsync();
        const string sent = "0af7651916cd43dd8448eb211c80319c";
        await using var host = LoggedHost(new RecordingLogger(), configure: b =>
        {
            if (withTelemetry) b.SendsTelemetryTo(receiver.Url);
        });
        using var client = host.CreateClient();
        // "00" at the end: not recorded
        client.DefaultRequestHeaders.Add("traceparent", $"00-{sent}-b7ad6b7169203331-00");
        client.DefaultRequestHeaders.Add("tracestate", "who=client");
        client.DefaultRequestHeaders.Add("baggage", "who=client");

        var (first, second) = (await GetAsync(client, Plans), await GetAsync(client, Plans));

        Assert.All([first.Id, second.Id], id => Assert.Matches("^[0-9a-f]{32}$", id));
        Assert.Equal(3, new[] { sent, first.Id, second.Id }.Distinct().Count());
    }

    [Fact]
    public async Task Health_answers_200_whatever_the_size_of_the_body_and_writes_no_entry()
    {
        var log = new RecordedLog();
        await using var host = RecordedHost(log, permits: 3);
        using var client = host.CreateClient();

        for (var i = 0; i < 10; i++)
        {
            HttpContent body = new ByteArrayContent(new byte[65537]);
            using var request = new HttpRequestMessage(HttpMethod.Post, "/health")
            {
                Content = i % 2 == 0 ? body : new RequestLimitTests.ChunkedContent(body),
            };
            request.Headers.Add("X-Forwarded-For", "203.0.113.1");
            using var answer = await client.SendAsync(request, TestContext.Current.CancellationToken);
            Assert.Equal((HttpStatusCode.OK, "Healthy"), (answer.StatusCode, await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
        }

        // the address still has its three requests
        var served = new List<(HttpStatusCode Status, string Id)>();
        for (var i = 0; i < 3; i++) served.Add(await GetAsync(client, Plans, "203.0.113.1"));
        Assert.All(served, a => Assert.Equal(HttpStatusCode.OK, a.Status));
        await AssertOnlyRequestsAsync(log, served.Select(a => a.Id).ToArray());
    }

    // Larger than the largest body of the web server, which the test server does not have: only the headers are sent
    [Fact]
    public async Task Health_answers_200_to_a_body_declared_larger_than_the_web_server_takes()
    {
        var log = new RecordedLog();
        await using var host = RecordedHost(log);
        host.OnTheWebServer();
        using var client = host.CreateClient();
        using var socket = await SendRawAsync(client, "Content-Length: 40000000\r\n\r\n");

        Assert.StartsWith("HTTP/1.1 200", await ReadStatusAsync(socket));
        socket.Close();
        await AssertOnlyRequestsAsync(log, (await GetAsync(client, Plans)).Id);
    }

    [Fact]
    public async Task Health_with_a_body_that_cannot_be_read_answers_200_and_writes_no_stack()
    {
        var log = new RecordedLog();
        await using var host = RecordedHost(log);
        host.OnTheWebServer();
        using var client = host.CreateClient();
        using var socket = await SendRawAsync(client, "Transfer-Encoding: chunked\r\nConnection: close\r\n\r\nnot-a-number\r\n");

        // read to the end: the server has closed the connection, so it has done what it does with the body
        var answer = await new StreamReader(socket.GetStream()).ReadToEndAsync(TestContext.Current.CancellationToken);

        Assert.StartsWith("HTTP/1.1 200", answer);
        await AssertOnlyRequestsAsync(log, (await GetAsync(client, Plans)).Id);
    }

    [Fact]
    public async Task A_client_that_leaves_in_the_middle_of_a_body_to_health_writes_nothing()
    {
        var log = new RecordedLog();
        var health = new TellsWhenAPostToHealthRuns();
        await using var host = RecordedHost(log, configure: b => b.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(health)));
        host.OnTheWebServer();
        using var client = host.CreateClient();
        using (var socket = await SendRawAsync(client, "Transfer-Encoding: chunked\r\n\r\n5\r\nfirst\r\n"))
        {
            await Eventually.TrueAsync(() => Task.FromResult(health.Began.IsCompleted), "the request reaches the server");
            // closes without the last chunk
        }

        // only now what the server writes about it is all written
        await Eventually.TrueAsync(() => Task.FromResult(health.Ended.IsCompleted), "the server ends the request");

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(client, "/health")).Status);
        await AssertOnlyRequestsAsync(log, (await GetAsync(client, Plans)).Id);
    }

    [Fact]
    public async Task Each_file_of_the_document_served_writes_one_entry_and_the_refused_ones_one_warning()
    {
        var log = new RecordedLog();
        await using var host = RecordedHost(log, permits: 2, b => b.UseSetting("Swagger:Enabled", "true"));
        using var client = host.CreateClient();

        var served = new[] { await GetAsync(client, "/swagger/v1/swagger.json"), await GetAsync(client, "/swagger/index.html") };
        var refused = new[] { await GetAsync(client, "/swagger/v1/swagger.json"), await GetAsync(client, "/swagger/index.html") };

        Assert.All(served, a => Assert.Equal(HttpStatusCode.OK, a.Status));
        Assert.All(refused, a => Assert.Equal(HttpStatusCode.TooManyRequests, a.Status));
        await Eventually.TrueAsync(() => Task.FromResult(log.Entries.Count >= 3), "the entries are written");
        Assert.Equal(3, log.Entries.Count);
        Assert.All(served, a => Assert.Single(log.Entries, e => e.Text.StartsWith("Request completed", StringComparison.Ordinal) && e.Text.Contains(a.Id)));
        Assert.Single(log.Entries, e => e.Text.StartsWith("Limit of requests reached", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_health_that_fails_is_written_with_its_stack()
    {
        var log = new RecordedLog();
        await using var host = RecordedHost(log, configure: b => b.ConfigureTestServices(services =>
            services.AddSingleton<HealthCheckService, FailingHealth>()));
        using var client = host.CreateClient();

        var (status, id) = await GetAsync(client, "/health");

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        await Eventually.TrueAsync(() => Task.FromResult(log.Entries.Any(e => e.Text.Contains(id) && e.Text.StartsWith("Request completed", StringComparison.Ordinal))), "the entry is written");
        Assert.Single(log.Entries, e => e.Exception?.Message == FailingHealth.Message);
    }

    [Fact]
    public async Task An_error_500_writes_its_stack()
    {
        var log = new RecordedLog();
        await using var host = RecordedHost(log, configure: b =>
            b.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2"));
        using var client = host.CreateClient();

        var (status, _) = await GetAsync(client, "/api/admin/motorcycles");

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        Assert.Contains(log.Entries, e => e.Category == typeof(ErrorHandlingMiddleware).FullName && e.Exception?.StackTrace is not null);
    }

    /// <summary>At the levels of the versioned settings, where the library writes nothing of its own about a refused token.</summary>
    [Fact]
    public async Task Each_request_writes_one_entry_that_says_who_called_and_nothing_else_of_the_token()
    {
        var log = new RecordedLog();
        await using var host = RecordedHost(log);
        using var client = host.CreateClient();
        void Person(SecurityTokenDescriptor token)
        {
            token.Claims["name"] = "Ana Lima";
            token.Claims["email"] = "ana@example.test";
        }
        var good = api.Issuer.Token(["driver"], Person);
        var ended = api.Issuer.Token(["driver"], t => { Person(t); t.Expires = DateTime.UtcNow.AddHours(-1); });

        var signedIn = await GetAsync(client.SignIn(good), "/api/motorcycles/available");
        var notAllowed = await GetAsync(client, "/api/admin/motorcycles");
        var refused = await GetAsync(client.SignIn(ended), "/api/motorcycles/available");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized), (signedIn.Status, notAllowed.Status, refused.Status));
        await AssertOnlyRequestsAsync(log, signedIn.Id, notAllowed.Id, refused.Id);
        foreach (var (id, caller) in new[] { (signedIn.Id, TestIssuer.Subject), (notAllowed.Id, TestIssuer.Subject), (refused.Id, "anonymous") })
        {
            Assert.Contains($" - Caller: {caller} - ", Assert.Single(log.Entries, e => e.Text.Contains(id)).Text);
        }
        Assert.All(log.Entries, e => Assert.DoesNotMatch("Ana|example\\.test|eyJ", e.Text));
    }

    private sealed class FailingHealth : HealthCheckService
    {
        public const string Message = "the health service failed on purpose";

        public override Task<HealthReport> CheckHealthAsync(Func<HealthCheckRegistration, bool>? predicate, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException(Message);
    }

    /// <summary>"Nothing was written" is proven by a later request: its entry is there, and only the entries named.</summary>
    private static async Task AssertOnlyRequestsAsync(RecordedLog log, params string[] ids)
    {
        await Eventually.TrueAsync(() => Task.FromResult(ids.All(id => log.Entries.Any(e => e.Text.Contains(id)))), "the entries are written");
        Assert.All(log.Entries, e => Assert.True(e.Exception is null && ids.Any(id => e.Text.Contains(id)), $"{e.Category} {e.Level}: {e.Text} {e.Exception}"));
        Assert.Equal(ids.Length, log.Entries.Count);
    }

    /// <summary>A request to /health written byte by byte, for what an HTTP client does not send.</summary>
    private static async Task<TcpClient> SendRawAsync(HttpClient client, string rest)
    {
        var socket = new TcpClient();
        await socket.ConnectAsync("127.0.0.1", client.BaseAddress!.Port, TestContext.Current.CancellationToken);
        await socket.GetStream().WriteAsync(Encoding.ASCII.GetBytes($"POST /health HTTP/1.1\r\nHost: localhost\r\n{rest}"), TestContext.Current.CancellationToken);
        return socket;
    }

    private static async Task<string?> ReadStatusAsync(TcpClient socket) =>
        await new StreamReader(socket.GetStream()).ReadLineAsync(TestContext.Current.CancellationToken);

    private WebApplicationFactory<Program> RecordedHost(RecordedLog log, int permits = 0, Action<IWebHostBuilder>? configure = null) =>
        api.NewHost(b =>
        {
            b.UseSetting("RateLimit:PermitsPerMinute", permits.ToString(CultureInfo.InvariantCulture));
            b.ConfigureTestServices(services => services.AddSingleton<ILoggerFactory>(log));
            configure?.Invoke(b);
        });

    /// <summary>Outside the pipeline of the API: tells when a POST to /health began and when it ended.</summary>
    private sealed class TellsWhenAPostToHealthRuns : IStartupFilter
    {
        private readonly TaskCompletionSource _began = new();
        private readonly TaskCompletionSource _ended = new();

        public Task Began => _began.Task;
        public Task Ended => _ended.Task;

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, rest) =>
            {
                var watched = HttpMethods.IsPost(context.Request.Method) && context.Request.Path == "/health";
                if (watched) _began.TrySetResult();
                try
                {
                    await rest(context);
                }
                finally
                {
                    if (watched) _ended.TrySetResult();
                }
            });
            next(app);
        };
    }

    /// <summary>Closes the connection before the pipeline of the API runs, as a client that leaves does.</summary>
    private sealed class DropsTheConnectionWhenAsked : IStartupFilter
    {
        public const string Header = "X-Test-Leave";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, rest) =>
            {
                if (context.Request.Headers.ContainsKey(Header)) context.Abort();
                return rest(context);
            });
            next(app);
        };
    }

    /// <summary>Closes the connection after the limiter let the request pass, and lets the action answer.</summary>
    private sealed class DropsTheConnectionDuringTheAction : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (context.HttpContext.Request.Headers.ContainsKey(DropsTheConnectionWhenAsked.Header))
            {
                context.HttpContext.Abort();
                await Task.Delay(Timeout.Infinite, context.HttpContext.RequestAborted).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
            await next();
        }
    }

    /// <summary>An endpoint that reads nothing from the database.</summary>
    private const string Plans = "/api/rentals/plans";

    private WebApplicationFactory<Program> LoggedHost(RecordingLogger log, int permits = 0, Action<IWebHostBuilder>? configure = null) =>
        api.NewHost(b =>
        {
            b.UseSetting("RateLimit:PermitsPerMinute", permits.ToString(CultureInfo.InvariantCulture));
            b.ConfigureTestServices(services => services.AddSingleton<ILogger<RequestLoggingMiddleware>>(log));
            configure?.Invoke(b);
        });

    private static async Task<(HttpStatusCode Status, string Id)> GetAsync(HttpClient client, string path, string? forwardedFor = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (forwardedFor is not null) request.Headers.Add("X-Forwarded-For", forwardedFor);
        using var answer = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return (answer.StatusCode, Assert.Single(answer.Headers.GetValues("X-Request-ID")));
    }

    private sealed class RecordingLogger : ILogger<RequestLoggingMiddleware>
    {
        // requests overlap, and an entry may be written after its client has the answer
        public ConcurrentQueue<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue(formatter(state, exception));
    }
}
