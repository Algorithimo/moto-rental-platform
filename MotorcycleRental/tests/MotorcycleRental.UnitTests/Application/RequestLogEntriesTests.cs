using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using MotorcycleRental.Api.Limits;
using MotorcycleRental.Api.Middleware;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>Which entries a request writes to the log (#210).</summary>
public class RequestLogEntriesTests
{
    private readonly RecordingLogger<RequestLoggingMiddleware> _log = new();

    private static readonly TimeSpan Window = TimeSpan.FromSeconds(60);
    private readonly Stopped _clock = new();

    private RequestLoggingMiddleware Middleware(RequestDelegate next) =>
        new(next, _log, new LimitSettings(100, Window, 1, 1), _clock);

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
    public async Task The_entry_says_who_called_by_the_sub_of_the_token_cleaned_and_cut()
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "a-person\nRequest completed: forged" + new string('x', 600)), new Claim("name", "Ana Lima")], "Bearer"))
        };

        await Middleware(Answering(200)).InvokeAsync(context);

        var line = Assert.Single(_log.Lines);
        Assert.Contains(" - Caller: a-person", line);
        Assert.DoesNotContain('\n', line);
        Assert.Contains("xxx...(cut) - ", line);
        Assert.DoesNotContain("Ana Lima", line);
    }

    [Fact]
    public async Task The_entry_of_somebody_who_did_not_sign_in_says_anonymous()
    {
        await Middleware(Answering(401)).InvokeAsync(new DefaultHttpContext());

        Assert.Contains(" - Caller: anonymous - ", Assert.Single(_log.Lines));
    }

    [Fact]
    public async Task An_endpoint_outside_the_limit_that_did_not_answer_well_is_written()
    {
        var context = new DefaultHttpContext();
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new DisableRateLimitingAttribute()), "health"));

        await Middleware(Answering(503)).InvokeAsync(context);

        Assert.Contains("Status: 503 ", Assert.Single(_log.Lines));
    }

    [Fact]
    public async Task While_requests_go_on_being_refused_the_log_tells_it_once_in_each_window()
    {
        var middleware = Middleware(Answering(429));
        Task Refused() => middleware.InvokeAsync(new DefaultHttpContext());

        await Refused();
        await Refused();
        await Refused();
        _clock.Passes(Window - TimeSpan.FromMilliseconds(1));
        await Refused();
        Assert.Single(_log.Lines);

        _clock.Passes(TimeSpan.FromMilliseconds(1));
        await Refused();
        await Refused();

        Assert.Equal(2, _log.Lines.Count);
        Assert.All(_log.Lines, line => Assert.StartsWith("Limit of requests reached", line));
    }

    [Fact]
    public async Task A_refused_client_that_left_before_the_answer_was_written_writes_no_entry_of_its_own()
    {
        var middleware = Middleware(context =>
        {
            context.Response.StatusCode = 429;
            throw new OperationCanceledException();
        });

        for (var i = 0; i < 2; i++)
        {
            await Assert.ThrowsAsync<OperationCanceledException>(() => middleware.InvokeAsync(new DefaultHttpContext()));
        }

        Assert.StartsWith("Limit of requests reached", Assert.Single(_log.Lines));
    }

    /// <summary>The limiter leaves no status and calls nothing for a client that had left before it ran.</summary>
    [Fact]
    public async Task A_client_that_left_and_did_not_pass_the_limit_counts_as_refused()
    {
        var context = new DefaultHttpContext { RequestAborted = new CancellationToken(canceled: true) };

        await Middleware(_ => Task.CompletedTask).InvokeAsync(context);

        var line = Assert.Single(_log.Lines);
        Assert.StartsWith("Limit of requests reached", line);
        Assert.Contains("Status: 429 ", line);
    }

    [Fact]
    public async Task A_client_that_left_after_it_passed_the_limit_is_written_as_served()
    {
        var context = new DefaultHttpContext { RequestAborted = new CancellationToken(canceled: true) };

        await Middleware(c => RequestLoggingMiddleware.MarkPastTheLimit(c, _ => Task.CompletedTask)).InvokeAsync(context);

        Assert.StartsWith("Request completed", Assert.Single(_log.Lines));
    }

    /// <summary>A clock whose timestamp moves only when the test says so.</summary>
    private sealed class Stopped : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Passes(TimeSpan time) => _ticks += time.Ticks;
    }
}
