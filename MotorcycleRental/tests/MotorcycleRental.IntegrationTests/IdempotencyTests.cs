using System.Data.Common;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A request repeated with the same Idempotency-Key, against the real database (#73, ADR 0009). The scenarios are the
/// ones of docs/issues/073-idempotency-key/plan.md.
/// </summary>
[Collection(ApiCollection.Name)]
public class IdempotencyTests(ApiFixture api) : IAsyncLifetime
{
    private const string Key = "8e03978e-40d5-43e8-bc93-6894a57f9324";
    private const string Rentals = "/api/rentals";
    private const string StillRunning = "The first request with this Idempotency-Key is still running. Try again in a moment";
    private const string AnotherRequest = "This Idempotency-Key was already used with another request. Use a new key for a new request";
    private const string Malformed = "The header Idempotency-Key must have one value of 1 to 255 characters, with no control character";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>An answer to the byte, with the headers of a repetition.</summary>
    private sealed record Sent(HttpStatusCode Status, string? ContentType, string? Location, byte[] Bytes, string? Replayed, TimeSpan? RetryAfter)
    {
        public Answer Answer => new(Status, ContentType?.Split(';')[0], Location, JsonDocument.Parse(Bytes).RootElement);

        public override string ToString() => $"{(int)Status} {ContentType} replayed={Replayed} retry={RetryAfter} {Encoding.UTF8.GetString(Bytes)}";
    }

    private static async Task<Sent> SendAsync(HttpClient client, string path, object body, string? key = Key,
        string mediaType = "application/json", CancellationToken? giveUp = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(body as string ?? JsonSerializer.Serialize(body), Encoding.UTF8, mediaType)
        };
        if (key is not null) Assert.True(request.Headers.TryAddWithoutValidation("Idempotency-Key", key));

        using var response = await client.SendAsync(request, giveUp ?? TestContext.Current.CancellationToken);
        return new Sent(
            response.StatusCode,
            response.Content.Headers.ContentType?.ToString(),
            response.Headers.Location?.OriginalString,
            await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken),
            response.Headers.TryGetValues("Idempotency-Replayed", out var replayed) ? string.Join(",", replayed) : null,
            response.Headers.RetryAfter?.Delta);
    }

    private static void AssertReplayOf(Sent first, Sent repeated)
    {
        Assert.Null(first.Replayed);
        Assert.True(repeated.Replayed == "true", $"a replay expected: {repeated}");
        Assert.Equal((first.Status, first.ContentType, first.Location), (repeated.Status, repeated.ContentType, repeated.Location));
        Assert.Equal(first.Bytes, repeated.Bytes);
    }

    private static void AssertStillRunning(Sent answer)
    {
        answer.Answer.AssertRefused(StillRunning);
        Assert.Equal(TimeSpan.FromSeconds(1), answer.RetryAfter);
    }

    private async Task<object> RentalRequestAsync(int number = 1, string cnhType = "A") => new
    {
        driverId = (await api.Client.SignUpDriverAsync(cnhType, $"DRV-{number:000}", $"{10000000000000 + number}", $"{10000000000 + number}")).Id,
        motorcycleId = (await api.Client.RegisterMotorcycleAsync(plate: $"ABC1D{number:00}", identifier: $"MOTO-{number:000}")).Id,
        plan = "Days7"
    };

    private Task<int> RentalsAsync() => api.OnDatabaseAsync(db => db.Rentals.CountAsync());

    private Task<List<IdempotencyRecord>> KeysAsync() => api.OnDatabaseAsync(db => db.IdempotencyKeys.AsNoTracking().ToListAsync());

    /// <summary>A clock the test moves.</summary>
    private sealed class MovableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(ApiFixture.Today.AddHours(12), TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    /// <summary>Does something at the moment a rental is written, or another statement runs: waits, or fails.</summary>
    private sealed class WhenARentalIsStored(Func<Task> act, string statement = "INSERT INTO \"Rentals\"") : DbCommandInterceptor
    {
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains(statement)) await act();
            return result;
        }
    }

    /// <summary>A request held in the middle of its operation until the test lets it go.</summary>
    private sealed class Held
    {
        private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Set when the server learns that the client closed the connection.</summary>
        public ManualResetEventSlim ClientGone { get; } = new();

        public Task Reached => _reached.Task.WaitAsync(TimeSpan.FromSeconds(30));

        public void Release() => _released.TrySetResult();

        public Task HoldAsync()
        {
            _reached.TrySetResult();
            return _released.Task.WaitAsync(TimeSpan.FromSeconds(60));
        }
    }

    private WebApplicationFactory<Program> Host(TimeProvider? clock = null, Func<Task>? whenARentalIsStored = null, Action<IWebHostBuilder>? configure = null) =>
        api.NewHost(b =>
        {
            b.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(clock ?? new MovableClock());
                if (whenARentalIsStored is not null)
                    services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(new WhenARentalIsStored(whenARentalIsStored)));
            });
            configure?.Invoke(b);
        });

    /// <summary>Tells the test when the server learns that a client closed the connection.</summary>
    private sealed class SeesTheClientLeave(ManualResetEventSlim gone) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, rest) =>
            {
                context.RequestAborted.Register(gone.Set);
                return rest(context);
            });
            next(app);
        };
    }

    [Fact]
    public async Task The_first_request_with_a_key_is_answered_as_today_and_its_answer_is_stored()
    {
        var first = await SendAsync(api.Client, Rentals, await RentalRequestAsync());

        first.Answer.AssertCreated();
        Assert.Null(first.Replayed);
        var stored = Assert.Single(await KeysAsync());
        Assert.Equal((Key, 201, first.ContentType, first.Location), (stored.Key, stored.Status, stored.ContentType, stored.Location));
        Assert.Equal(first.Bytes, stored.Body);
        Assert.Equal(ApiFixture.Today.AddHours(12 + 24), stored.ExpiresAt);
    }

    [Fact]
    public async Task Without_a_key_nothing_is_stored_and_a_repeated_rental_is_refused_as_today()
    {
        var request = await RentalRequestAsync();

        (await SendAsync(api.Client, Rentals, request, key: null)).Answer.AssertCreated();
        var repeated = await SendAsync(api.Client, Rentals, request, key: null);

        repeated.Answer.AssertRefused("Driver already has an active rental");
        Assert.Null(repeated.Replayed);
        Assert.Empty(await KeysAsync());
    }

    [Fact]
    public async Task A_repeated_rental_gets_the_first_answer_and_there_is_one_rental()
    {
        var request = await RentalRequestAsync();

        var first = await SendAsync(api.Client, Rentals, request);
        var repeated = await SendAsync(api.Client, Rentals, request);

        first.Answer.AssertCreated();
        AssertReplayOf(first, repeated);
        var rental = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal((first.Answer.Id, RentalStatus.Active), (rental.Id, rental.Status));
    }

    [Fact]
    public async Task A_repeated_request_gets_the_first_refusal_even_after_its_cause_is_gone()
    {
        var request = await RentalRequestAsync(cnhType: "B");

        var first = await SendAsync(api.Client, Rentals, request);
        first.Answer.AssertShape(HttpStatusCode.Conflict);
        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlAsync($"""UPDATE "Drivers" SET "CNHType" = (SELECT 'A')"""));
        var repeated = await SendAsync(api.Client, Rentals, request);

        AssertReplayOf(first, repeated);
        Assert.Equal(0, await RentalsAsync());
        // a new key is a new request
        (await SendAsync(api.Client, Rentals, request, key: "another")).Answer.AssertCreated();
    }

    [Theory]
    [InlineData("{}", "application/json", HttpStatusCode.BadRequest)]
    [InlineData("not json", "application/json", HttpStatusCode.BadRequest)]
    [InlineData("x", "text/plain", HttpStatusCode.UnsupportedMediaType)]
    public async Task A_repeated_request_that_is_not_valid_gets_the_same_answer(string body, string mediaType, HttpStatusCode status)
    {
        var first = await SendAsync(api.Client, Rentals, body, mediaType: mediaType);
        var repeated = await SendAsync(api.Client, Rentals, body, mediaType: mediaType);

        first.Answer.AssertShape(status);
        AssertReplayOf(first, repeated);
    }

    [Fact]
    public async Task A_key_used_with_another_body_is_refused_and_the_first_answer_is_kept()
    {
        var one = await RentalRequestAsync(1);
        var another = await RentalRequestAsync(2);
        var first = await SendAsync(api.Client, Rentals, one);

        var other = await SendAsync(api.Client, Rentals, another);

        other.Answer.AssertProblem(HttpStatusCode.UnprocessableEntity, AnotherRequest);
        Assert.Null(other.Replayed);
        Assert.Equal(1, await RentalsAsync());
        AssertReplayOf(first, await SendAsync(api.Client, Rentals, one));
    }

    [Fact]
    public async Task While_the_first_request_runs_a_repeated_one_is_told_to_wait()
    {
        var held = new Held();
        await using var host = Host(whenARentalIsStored: held.HoldAsync);
        using var client = host.CreateClient();
        var request = await RentalRequestAsync();

        var running = SendAsync(client, Rentals, request);
        await held.Reached;
        var early = await SendAsync(client, Rentals, request);
        held.Release();
        var first = await running;

        AssertStillRunning(early);
        first.Answer.AssertCreated();
        AssertReplayOf(first, await SendAsync(client, Rentals, request));
        Assert.Equal(1, await RentalsAsync());
    }

    [Fact]
    public async Task One_rental_asked_many_times_at_the_same_moment_with_one_key_is_created_once_and_nobody_is_told_it_failed()
    {
        var request = await RentalRequestAsync();

        var answers = await Together.RunAsync(Enumerable.Range(0, 12).Select(_ => (Func<Task<Sent>>)(() => SendAsync(api.Client, Rentals, request))));

        Assert.Equal(1, await RentalsAsync());
        AssertOneAppliedAndTheOthersWaitOrRepeat(answers);
    }

    [Fact]
    public async Task One_return_sent_many_times_at_the_same_moment_with_one_key_is_settled_once()
    {
        var rental = (await SendAsync(api.Client, Rentals, await RentalRequestAsync())).Answer;

        var answers = await Together.RunAsync(Enumerable.Range(0, 12).Select(_ => (Func<Task<Sent>>)(() =>
            SendAsync(api.Client, $"{Rentals}/{rental.Id}/return", new { returnDate = "2030-06-20" }))));

        var first = AssertOneAppliedAndTheOthersWaitOrRepeat(answers);
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal((RentalStatus.Completed, first.Answer.Amount("finalAmount")), (stored.Status, stored.FinalAmount));
    }

    private static Sent AssertOneAppliedAndTheOthersWaitOrRepeat(Sent[] answers)
    {
        var all = string.Join(" | ", answers.Select(a => a.ToString()));
        var done = answers.Where(a => a.Answer.Body.TryGetProperty("success", out var success) && success.GetBoolean()).ToList();
        Assert.True(done.Count(a => a.Replayed is null) == 1, all);

        var first = done.Single(a => a.Replayed is null);
        Assert.All(done.Where(a => a != first), a => AssertReplayOf(first, a));
        Assert.All(answers.Except(done), AssertStillRunning);
        return first;
    }

    [Fact]
    public async Task A_repeated_return_gets_the_first_settlement()
    {
        var rental = (await SendAsync(api.Client, Rentals, await RentalRequestAsync(), key: null)).Answer;
        var path = $"{Rentals}/{rental.Id}/return";

        var first = await SendAsync(api.Client, path, new { returnDate = "2030-06-20" });
        var repeated = await SendAsync(api.Client, path, new { returnDate = "2030-06-20" });

        Assert.Equal(HttpStatusCode.OK, first.Status);
        AssertReplayOf(first, repeated);
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal((RentalStatus.Completed, repeated.Answer.Amount("finalAmount")), (stored.Status, stored.FinalAmount));
    }

    [Fact]
    public async Task A_key_is_forgotten_24_hours_after_the_first_request()
    {
        var clock = new MovableClock();
        await using var host = Host(clock);
        using var client = host.CreateClient();
        var request = await RentalRequestAsync();
        var first = await SendAsync(client, Rentals, request);

        clock.Now += TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1);
        AssertReplayOf(first, await SendAsync(client, Rentals, request));

        clock.Now += TimeSpan.FromSeconds(1);
        var afterwards = await SendAsync(client, Rentals, request);
        Assert.Null(afterwards.Replayed);
        afterwards.Answer.AssertRefused("Driver already has an active rental");
    }

    [Fact]
    public async Task A_claim_whose_process_died_is_given_to_the_next_request_after_its_time()
    {
        // The process that "dies" is a host whose operation stops in the middle and never ends in time. It stops before
        // it locks the motorcycle: the database ends the transaction of a process that dies, and not of one held here.
        var clock = new MovableClock();
        var held = new Held();
        await using var dying = Host(clock, configure: b => b.ConfigureTestServices(services => services.ConfigureDbContext<AppDbContext>(
            options => options.AddInterceptors(new WhenARentalIsStored(held.HoldAsync, "FROM \"Drivers\"")))));
        await using var other = Host(clock);
        using var dyingClient = dying.CreateClient();
        using var client = other.CreateClient();
        var request = await RentalRequestAsync();
        var lost = SendAsync(dyingClient, Rentals, request);
        await held.Reached;

        clock.Now += TimeSpan.FromSeconds(59);
        AssertStillRunning(await SendAsync(client, Rentals, request));

        clock.Now += TimeSpan.FromSeconds(1);
        var first = await SendAsync(client, Rentals, request);
        first.Answer.AssertCreated();

        // it was only slow: the rule of the business answers it, and its answer does not replace the one that is kept
        held.Release();
        (await lost).Answer.AssertShape(HttpStatusCode.Conflict);
        AssertReplayOf(first, await SendAsync(client, Rentals, request));
        Assert.Equal(1, await RentalsAsync());
    }

    [Fact]
    public async Task A_failure_is_not_stored_and_the_same_key_runs_again()
    {
        var fails = true;
        await using var host = Host(whenARentalIsStored: () => fails ? throw new IOException("injected") : Task.CompletedTask);
        using var client = host.CreateClient();
        var request = await RentalRequestAsync();

        var failure = await SendAsync(client, Rentals, request);
        var keysAfterTheFailure = await KeysAsync();
        fails = false;
        var again = await SendAsync(client, Rentals, request);

        failure.Answer.AssertShape(HttpStatusCode.InternalServerError);
        Assert.Empty(keysAfterTheFailure);
        again.Answer.AssertCreated();
        Assert.Null(again.Replayed);
        Assert.Equal(1, await RentalsAsync());
    }

    [Fact]
    public async Task The_same_key_on_two_addresses_is_two_keys()
    {
        var one = (await SendAsync(api.Client, Rentals, await RentalRequestAsync(1), key: null)).Answer.Id;
        var two = (await SendAsync(api.Client, Rentals, await RentalRequestAsync(2), key: null)).Answer.Id;

        var first = await SendAsync(api.Client, $"{Rentals}/{one}/return", new { returnDate = "2030-06-20" });
        var second = await SendAsync(api.Client, $"{Rentals}/{two}/return", new { returnDate = "2030-06-20" });

        Assert.Equal((HttpStatusCode.OK, one, null), (first.Status, first.Answer.Id, first.Replayed));
        Assert.Equal((HttpStatusCode.OK, two, null), (second.Status, second.Answer.Id, second.Replayed));
        Assert.Equal(2, (await KeysAsync()).Count);
    }

    /// <summary>On the real web server: the one of the tests in memory drops an empty header.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("a\tb")]
    [InlineData("256")]
    public async Task A_malformed_key_is_refused_and_nothing_runs(string key)
    {
        await using var host = OnTheWebServer(Host());
        using var client = host.CreateClient();

        var refused = await SendAsync(client, Rentals, await RentalRequestAsync(), key == "256" ? new string('k', 256) : key);

        refused.Answer.AssertProblem(HttpStatusCode.BadRequest, Malformed);
        Assert.Equal(0, await RentalsAsync());
        Assert.Empty(await KeysAsync());
    }

    /// <summary>On the real web server: the one of the tests in memory does not end the call before the operation does.</summary>
    [Fact]
    public async Task When_the_client_gives_up_the_operation_ends_and_its_whole_answer_is_kept()
    {
        var held = new Held();
        await using var host = OnTheWebServer(Host(whenARentalIsStored: held.HoldAsync,
            configure: b => b.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new SeesTheClientLeave(held.ClientGone)))));
        using var client = host.CreateClient();
        var request = await RentalRequestAsync();
        using var giveUp = new CancellationTokenSource();

        var lost = SendAsync(client, Rentals, request, giveUp: giveUp.Token);
        await held.Reached;
        await giveUp.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => lost);
        await Task.Run(() => Assert.True(held.ClientGone.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken), "the server saw the client leave"), TestContext.Current.CancellationToken);
        held.Release();

        Sent? repeated = null;
        await Eventually.TrueAsync(async () => (repeated = await SendAsync(client, Rentals, request)).RetryAfter is null, "the first request ends");
        Assert.True(repeated!.Replayed == "true", $"a replay expected: {repeated}");
        repeated.Answer.AssertCreated();
        Assert.Equal(repeated.Answer.Id, (await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync())).Id);
    }

    private static WebApplicationFactory<Program> OnTheWebServer(WebApplicationFactory<Program> host)
    {
        host.UseKestrel(0);
        return host;
    }

    [Fact]
    public async Task A_replayed_answer_counts_for_the_limit_of_requests()
    {
        await using var host = Host(configure: b => b.UseSetting("RateLimit:PermitsPerMinute", "2"));
        using var client = host.CreateClient();
        var request = await RentalRequestAsync();

        var first = await SendAsync(client, Rentals, request);
        AssertReplayOf(first, await SendAsync(client, Rentals, request));

        (await SendAsync(client, Rentals, request)).Answer.AssertShape(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task A_body_over_the_limit_is_refused_before_the_key_is_looked_at()
    {
        var refused = await SendAsync(api.Client, Rentals, new string(' ', 65537), key: new string('k', 256));

        refused.Answer.AssertProblem(HttpStatusCode.RequestEntityTooLarge, "The request body is too large");
        Assert.Empty(await KeysAsync());
    }

    [Fact]
    public async Task An_endpoint_that_did_not_ask_for_it_ignores_the_key()
    {
        var rental = (await SendAsync(api.Client, Rentals, await RentalRequestAsync(), key: null)).Answer.Id;

        for (var i = 0; i < 2; i++)
        {
            var simulated = await SendAsync(api.Client, $"{Rentals}/{rental}/simulate-return", new { returnDate = "2030-06-20" });
            Assert.Equal((HttpStatusCode.OK, null), (simulated.Status, simulated.Replayed));
        }

        Assert.Empty(await KeysAsync());
    }

    [Fact]
    public async Task The_document_of_the_API_describes_the_key_on_the_endpoints_that_take_it()
    {
        await using var host = api.NewHost(b => b.UseSetting("Swagger:Enabled", "true"));
        using var client = host.CreateClient();

        var document = await client.ReadAsync("/swagger/v1/swagger.json");

        var described = document.Body.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(operation => (Name: $"{operation.Name} {path.Name}", operation.Value)))
            .Where(o => o.Value.TryGetProperty("parameters", out var parameters)
                && parameters.EnumerateArray().Any(p => p.GetProperty("name").GetString() == "Idempotency-Key"))
            .ToList();
        Assert.Equal(["post /api/rentals", "post /api/rentals/{id}/return"], described.Select(o => o.Name).Order(StringComparer.Ordinal));
        Assert.All(described, operation =>
        {
            var header = operation.Value.GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Idempotency-Key");
            Assert.Equal("header", header.GetProperty("in").GetString());
            Assert.False(header.TryGetProperty("required", out var required) && required.GetBoolean());
            Assert.Equal(255, header.GetProperty("schema").GetProperty("maxLength").GetInt32());
            Assert.Contains("Idempotency-Replayed", header.GetProperty("description").GetString());
            Assert.Contains("Retry-After", operation.Value.GetProperty("responses").GetProperty("409").GetProperty("description").GetString());
            Assert.Contains("another request", operation.Value.GetProperty("responses").GetProperty("422").GetProperty("description").GetString());
        });
    }
}
