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

    [Fact]
    public async Task A_path_longer_than_the_maximum_is_written_cut_and_marked_as_cut()
    {
        var log = new RecordingLogger<RequestLoggingMiddleware>();
        var middleware = new RequestLoggingMiddleware(_ => Task.CompletedTask, log);
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/" + new string('a', 5000);

        await middleware.InvokeAsync(context);

        Assert.NotEmpty(log.Lines);
        Assert.All(log.Lines, line => Assert.InRange(line.Length, 1, 700));
        Assert.All(log.Lines, line => Assert.Contains("...(cut)", line));
    }

    [Fact]
    public async Task The_longest_path_of_the_api_is_written_whole()
    {
        var log = new RecordingLogger<RequestLoggingMiddleware>();
        var middleware = new RequestLoggingMiddleware(_ => Task.CompletedTask, log);
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        // 50 characters is the longest identifier of a driver, and each of these is written as 9
        context.Request.Path = "/api/drivers/by-identifier/" + new string('\u4e2d', 50);
        var written = "/api/drivers/by-identifier/" + string.Concat(Enumerable.Repeat("%E4%B8%AD", 50));

        await middleware.InvokeAsync(context);

        Assert.NotEmpty(log.Lines);
        Assert.All(log.Lines, line => Assert.Contains(written + " ", line));
        Assert.All(log.Lines, line => Assert.DoesNotContain("...(cut)", line));
    }

    [Fact]
    public async Task A_method_longer_than_the_maximum_is_written_cut_and_marked_as_cut()
    {
        var log = new RecordingLogger<RequestLoggingMiddleware>();
        var middleware = new RequestLoggingMiddleware(_ => Task.CompletedTask, log);
        var context = new DefaultHttpContext();
        context.Request.Method = new string('G', 5000);
        context.Request.Path = "/";

        await middleware.InvokeAsync(context);

        Assert.NotEmpty(log.Lines);
        Assert.All(log.Lines, line => Assert.InRange(line.Length, 1, 700));
        Assert.All(log.Lines, line => Assert.Contains("...(cut)", line));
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
