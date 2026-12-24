using System.Net;
using Microsoft.AspNetCore.Hosting;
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

    private sealed class RecordingLogger : ILogger<RequestLoggingMiddleware>
    {
        public List<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception));
    }
}
