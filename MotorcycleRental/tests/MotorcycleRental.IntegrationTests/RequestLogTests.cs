using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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
        host.UseKestrel(0);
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
        host.UseKestrel(0);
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
            b.UseSetting("RateLimit:PermitsPerMinute", permits.ToString());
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
