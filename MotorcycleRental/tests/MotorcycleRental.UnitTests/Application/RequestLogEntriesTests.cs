using Microsoft.AspNetCore.Http;
using MotorcycleRental.Api.Middleware;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>Which entries a request writes to the log (#210).</summary>
public class RequestLogEntriesTests
{
    private readonly RecordingLogger<RequestLoggingMiddleware> _log = new();

    private RequestLoggingMiddleware Middleware(RequestDelegate next) => new(next, _log);

    private static RequestDelegate Answering(int status) => context =>
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    };

    [Theory]
    [InlineData(200)]
    [InlineData(201)]
    [InlineData(404)]
    public async Task A_served_request_writes_one_entry_with_the_status_the_client_received(int status)
    {
        await Middleware(Answering(status)).InvokeAsync(new DefaultHttpContext());

        var line = Assert.Single(_log.Lines);
        Assert.StartsWith("Request completed", line);
        Assert.Contains($"Status: {status} ", line);
    }
}
