using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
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

    [Fact]
    public async Task An_endpoint_outside_the_limit_that_did_not_answer_well_is_written()
    {
        var context = new DefaultHttpContext();
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new DisableRateLimitingAttribute()), "health"));

        await Middleware(Answering(503)).InvokeAsync(context);

        Assert.Contains("Status: 503 ", Assert.Single(_log.Lines));
    }
}
