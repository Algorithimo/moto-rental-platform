using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Hosting;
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
