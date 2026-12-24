using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Api.Middleware;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>A value that comes from the request must not be able to write a second line in the log.</summary>
public class LoggedRequestValuesTests
{
    private const string Forged = "abc\r\n[10:00:00 INF] Driver created: 00000000-0000-0000-0000-000000000001";

    [Fact]
    public async Task A_request_path_with_a_line_break_is_logged_as_one_line()
    {
        var log = new RecordingLogger<RequestLoggingMiddleware>();
        var middleware = new RequestLoggingMiddleware(_ => Task.CompletedTask, log);
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/api/drivers/identifier/" + Forged;

        await middleware.InvokeAsync(context);

        Assert.Equal(2, log.Lines.Count);
        Assert.All(log.Lines, line => Assert.DoesNotContain('\n', line));
        Assert.All(log.Lines, line => Assert.DoesNotContain('\r', line));
        Assert.All(log.Lines, line => Assert.Contains("/api/drivers/identifier/abc", line));
    }

    [Fact]
    public async Task A_request_method_with_a_line_break_is_logged_as_one_line()
    {
        var log = new RecordingLogger<RequestLoggingMiddleware>();
        var middleware = new RequestLoggingMiddleware(_ => Task.CompletedTask, log);
        var context = new DefaultHttpContext();
        context.Request.Method = "GET\nFAKE";
        context.Request.Path = "/health";

        await middleware.InvokeAsync(context);

        Assert.All(log.Lines, line => Assert.DoesNotContain('\n', line));
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception));
    }
}
