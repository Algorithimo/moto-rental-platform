using System.Data.Common;
using System.Net;
using System.Security.Cryptography;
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
using Microsoft.Extensions.Logging;
using MotorcycleRental.Api.Middleware;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Idempotency;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A request repeated with the same Idempotency-Key, against the real database (#73, ADR 0009). The scenarios are the
/// ones of docs/milestone-1/073-idempotency-key/plan.md.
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

    /// <summary>The request of person number <paramref name="number"/>, who signs up for it.</summary>
    private async Task<object> RentalRequestAsync(int number = 1, string cnhType = "A")
    {
        (await api.Person(number).SignUpWithPhotoAsync(cnhType, $"{10000000000000 + number}", $"{10000000000 + number}")).AssertCreated();
        return new
        {
            motorcycleId = (await api.Client.RegisterMotorcycleAsync(plate: $"ABC1D{number:00}", identifier: $"MOTO-{number:000}")).Id,
            plan = "Days7"
        };
    }

    private Task<int> RentalsAsync() => api.OnDatabaseAsync(db => db.Rentals.CountAsync());

    private Task<Rental> OnlyRentalAsync() => api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());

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

    private const string KeysAreRemoved = "DELETE FROM \"IdempotencyKeys\" WHERE \"Id\" = ANY";
    private const string AnAnswerIsKept = "UPDATE \"IdempotencyKeys\"";

    /// <summary>Does something when a statement of the keys runs: waits, or fails.</summary>
    private sealed class WhenAKeyIsWritten(Func<CancellationToken, Task> act, string statement) : DbCommandInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains(statement)) await act(cancellationToken);
            return result;
        }
    }

    private static Action<IWebHostBuilder> OnKeys(Func<CancellationToken, Task> act, string statement = KeysAreRemoved) => b => b.ConfigureTestServices(services =>
        services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(new WhenAKeyIsWritten(act, statement))));

    /// <summary>A key that expired long enough ago to be removed.</summary>
    private Task<KeyHolder?> SeedExpiredKeyAsync(MovableClock clock) => api.OnDatabaseAsync(db =>
    {
        var at = clock.Now.UtcDateTime.AddHours(-25);
        return new IdempotencyStore(db).ClaimAsync(new IdempotencyClaim(Guid.NewGuid(), "old", "old", "hash", at, at.AddSeconds(60)));
    });

    private Task<bool> HasKeyAsync(string key) => api.OnDatabaseAsync(db => db.IdempotencyKeys.AnyAsync(r => r.Key == key));

    private Task UntilRemovedAsync(string key) => Eventually.TrueAsync(async () => !await HasKeyAsync(key), $"the key {key} is removed");

    /// <summary>A request that takes a key and creates nothing: it starts a removal.</summary>
    private static async Task StartARemovalAsync(HttpClient client, string key) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, Rentals, "{}", key)).Status);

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

    private const string ARentalIsChanged = "UPDATE \"Rentals\"";
    private static readonly object On18June = new { returnDate = "2030-06-18" };

    private WebApplicationFactory<Program> Host(TimeProvider? clock = null, Func<Task>? whenARentalIsStored = null,
        Action<IWebHostBuilder>? configure = null, string statement = "INSERT INTO \"Rentals\"") =>
        api.NewHost(b =>
        {
            b.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(clock ?? new MovableClock());
                if (whenARentalIsStored is not null)
                    services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(new WhenARentalIsStored(whenARentalIsStored, statement)));
            });
            configure?.Invoke(b);
        });

    /// <summary>Tells the test when the server learns that a client closed the connection.</summary>
    internal sealed class SeesTheClientLeave(ManualResetEventSlim gone) : IStartupFilter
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
    public async Task A_401_is_not_kept_and_the_repetition_with_a_good_token_runs()
    {
        var body = await RentalRequestAsync();
        using var client = api.NewClient().SignIn(api.Issuer.Token(["driver"], t => t.Expires = DateTime.UtcNow.AddHours(-1)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, Rentals, body)).Status);
        Assert.Empty(await KeysAsync());

        var repeated = await SendAsync(client.SignIn(api.Issuer.Token(["driver"])), Rentals, body);
        repeated.Answer.AssertCreated();
        Assert.Null(repeated.Replayed);
    }

    /// <summary>The answer was lost, and the client renewed its token before it sent the request again.</summary>
    [Fact]
    public async Task A_repetition_with_a_new_token_gets_the_answer_that_was_kept()
    {
        var body = await RentalRequestAsync();
        using var client = api.NewClient().SignIn(api.Issuer.Token(["driver"]));
        var first = await SendAsync(client, Rentals, body);
        first.Answer.AssertCreated();

        var repeated = await SendAsync(client.SignIn(api.Issuer.Token(["driver"], t => t.Expires = DateTime.UtcNow.AddMinutes(5))), Rentals, body);

        AssertReplayOf(first, repeated);
        Assert.Equal(1, await RentalsAsync());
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

        var first = (await SendAsync(api.Client, Rentals, request, key: null)).Answer;
        first.AssertCreated();
        var repeated = await SendAsync(api.Client, Rentals, request, key: null);

        repeated.Answer.AssertRefused("Driver already has an active rental");
        Assert.Null(repeated.Replayed);
        Assert.Empty(await KeysAsync());
        var listed = await api.Client.OnlyRentalOfAsync(first.Data.GetProperty("driverId").GetGuid());
        Assert.Equal((first.Id, "Active"), (listed.GetProperty("id").GetGuid(), listed.GetProperty("status").GetString()));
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
            SendAsync(api.Client, $"{Rentals}/{rental.Id}/return", new { returnDate = "2030-06-18" }))));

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

        var first = await SendAsync(api.Client, path, new { returnDate = "2030-06-18" });
        var repeated = await SendAsync(api.Client, path, new { returnDate = "2030-06-18" });

        Assert.Equal(HttpStatusCode.OK, first.Status);
        AssertReplayOf(first, repeated);
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal((RentalStatus.Completed, repeated.Answer.Amount("finalAmount")), (stored.Status, stored.FinalAmount));
        var payment = await api.OnDatabaseAsync(db => db.Payments.AsNoTracking().SingleAsync());
        Assert.Equal((stored.Id, 21000L), (payment.RentalId, payment.AmountInCents));
    }

    [Fact]
    public async Task A_repeated_return_gets_the_first_refusal_even_after_the_rental_was_returned()
    {
        var rental = (await SendAsync(api.Client, Rentals, await RentalRequestAsync(), key: null)).Answer;
        var path = $"{Rentals}/{rental.Id}/return";
        var afterTheEnd = new { returnDate = "2030-06-20" };
        var clock = new MovableClock();
        await using var host = Host(clock);
        using var client = host.CreateClient();

        var first = await SendAsync(client, path, afterTheEnd);
        var done = await SendAsync(client, path, new { returnDate = "2030-06-18" }, key: "another");
        var repeated = await SendAsync(client, path, afterTheEnd);

        first.Answer.AssertRefused("Return date cannot be after the expected end of the rental. Send a date up to it, or today's date if it has already passed");
        Assert.Equal(HttpStatusCode.OK, done.Status);
        // run again, it would say "Rental is not active"
        AssertReplayOf(first, repeated);

        clock.Now += TimeSpan.FromHours(24);
        var afterwards = await SendAsync(client, path, afterTheEnd);

        afterwards.Answer.AssertRefused("Rental is not active");
        Assert.Null(afterwards.Replayed);
        await AssertReturnedOn18JuneAsync();
    }

    private async Task AssertReturnedOn18JuneAsync()
    {
        var stored = await OnlyRentalAsync();
        Assert.Equal((RentalStatus.Completed, new DateTime(2030, 6, 18), 210m), (stored.Status, stored.ReturnDate, stored.FinalAmount));
    }

    private async Task AssertNotReturnedAsync()
    {
        var stored = await OnlyRentalAsync();
        Assert.Equal((RentalStatus.Active, null, null), (stored.Status, stored.ReturnDate, stored.FinalAmount));
    }

    private async Task<string> ReturnOfANewRentalAsync() =>
        $"{Rentals}/{(await SendAsync(api.Client, Rentals, await RentalRequestAsync(), key: null)).Answer.Id}/return";

    [Fact]
    public async Task A_return_that_failed_with_500_runs_again_with_the_same_key()
    {
        var path = await ReturnOfANewRentalAsync();
        var fails = true;
        await using var host = Host(whenARentalIsStored: () => fails ? throw new IOException("injected") : Task.CompletedTask, statement: ARentalIsChanged);
        using var client = host.CreateClient();

        var failure = await SendAsync(client, path, On18June);
        Assert.Empty(await KeysAsync());
        await AssertNotReturnedAsync();
        fails = false;
        var again = await SendAsync(client, path, On18June);

        failure.Answer.AssertShape(HttpStatusCode.InternalServerError);
        Assert.Equal((HttpStatusCode.OK, null), (again.Status, again.Replayed));
        await AssertReturnedOn18JuneAsync();
    }

    /// <summary>On the real web server: the one of the tests in memory drops an empty header.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("a\tb")]
    [InlineData("256")]
    public async Task A_return_with_a_malformed_key_is_refused_and_nothing_runs(string key)
    {
        var path = await ReturnOfANewRentalAsync();
        await using var host = Host().OnTheWebServer();
        using var client = host.CreateClient();

        var refused = await SendAsync(client, path, On18June, key == "256" ? new string('k', 256) : key);

        await AssertNotReturnedAsync();
        refused.Answer.AssertProblem(HttpStatusCode.BadRequest, Malformed);
        Assert.Empty(await KeysAsync());
    }

    [Fact]
    public async Task While_the_first_return_runs_a_repeated_one_is_told_to_wait()
    {
        var path = await ReturnOfANewRentalAsync();
        var held = new Held();
        await using var host = Host(whenARentalIsStored: held.HoldAsync, statement: ARentalIsChanged);
        using var client = host.CreateClient();

        var running = SendAsync(client, path, On18June);
        try
        {
            await held.Reached;
            AssertStillRunning(await SendAsync(api.Client, path, On18June));
        }
        finally
        {
            held.Release();
        }
        var first = await running;

        Assert.Equal(HttpStatusCode.OK, first.Status);
        AssertReplayOf(first, await SendAsync(api.Client, path, On18June));
        await AssertReturnedOn18JuneAsync();
    }

    [Fact]
    public async Task A_key_of_a_return_used_with_another_date_is_refused_and_the_first_answer_is_kept()
    {
        var path = await ReturnOfANewRentalAsync();
        var first = await SendAsync(api.Client, path, On18June);

        var other = await SendAsync(api.Client, path, new { returnDate = "2030-06-17" });

        other.Answer.AssertProblem(HttpStatusCode.UnprocessableEntity, AnotherRequest);
        Assert.Null(other.Replayed);
        await AssertReturnedOn18JuneAsync();
        AssertReplayOf(first, await SendAsync(api.Client, path, On18June));
    }

    [Fact]
    public async Task A_refusal_is_forgotten_24_hours_after_and_the_request_runs_again()
    {
        var clock = new MovableClock();
        await using var host = Host(clock);
        using var client = host.CreateClient();
        var request = await RentalRequestAsync(cnhType: "B");
        var first = await SendAsync(client, Rentals, request);
        first.Answer.AssertShape(HttpStatusCode.Conflict);
        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlAsync($"""UPDATE "Drivers" SET "CNHType" = (SELECT 'A')"""));

        clock.Now += TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1);
        AssertReplayOf(first, await SendAsync(client, Rentals, request));
        Assert.Equal(0, await RentalsAsync());

        clock.Now += TimeSpan.FromSeconds(1);
        var afterwards = await SendAsync(client, Rentals, request);
        afterwards.Answer.AssertCreated();
        Assert.Null(afterwards.Replayed);
        Assert.Equal(1, await RentalsAsync());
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
    public async Task A_rental_saved_by_a_process_that_died_is_refused_after_its_time_and_is_in_the_list()
    {
        await AssertRefusedAfterItsTimeAsync(Rentals, await RentalRequestAsync(), "Driver already has an active rental", async () =>
        {
            var stored = await OnlyRentalAsync();
            var listed = await api.Client.OnlyRentalOfAsync(stored.DriverId);
            Assert.Equal((stored.Id, "Active"), (listed.GetProperty("id").GetGuid(), listed.GetProperty("status").GetString()));
        });
    }

    [Fact]
    public async Task A_return_saved_by_a_process_that_died_is_refused_after_its_time_and_is_in_the_list()
    {
        await AssertRefusedAfterItsTimeAsync(await ReturnOfANewRentalAsync(), On18June, "Rental is not active", async () =>
        {
            await AssertReturnedOn18JuneAsync();
            var stored = await OnlyRentalAsync();
            var listed = await api.Client.OnlyRentalOfAsync(stored.DriverId);
            Assert.Equal((stored.Id, "Completed", 210m),
                (listed.GetProperty("id").GetGuid(), listed.GetProperty("status").GetString(), listed.GetProperty("finalAmount").GetDecimal()));
        });
    }

    /// <summary>
    /// The process that "dies" is a host held after the operation was saved and before its answer is kept; the repetitions
    /// go to another host. <paramref name="assertDoneOnce"/> reads the record and the list of the driver.
    /// </summary>
    private async Task AssertRefusedAfterItsTimeAsync(string path, object body, string refusal, Func<Task> assertDoneOnce)
    {
        var clock = new MovableClock();
        var held = new Held();
        await using var dying = Host(clock, configure: OnKeys(_ => held.HoldAsync(), AnAnswerIsKept));
        await using var other = Host(clock);
        using var dyingClient = dying.CreateClient();
        using var client = other.CreateClient();

        var lost = SendAsync(dyingClient, path, body);
        try
        {
            await held.Reached;
            await assertDoneOnce();

            clock.Now += TimeSpan.FromSeconds(59);
            AssertStillRunning(await SendAsync(client, path, body));

            clock.Now += TimeSpan.FromSeconds(1);
            var refused = await SendAsync(client, path, body);
            refused.Answer.AssertRefused(refusal);
            Assert.Null(refused.Replayed);
            await assertDoneOnce();

            // it was only slow: its answer does not take the place of the one that is kept
            held.Release();
            Assert.True((await lost).Answer.Body.GetProperty("success").GetBoolean());
            AssertReplayOf(refused, await SendAsync(client, path, body));
        }
        finally
        {
            held.Release();
        }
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
    public async Task A_rental_that_fails_for_a_cause_nobody_expected_is_500_with_its_stack_in_the_log_and_the_key_is_free()
    {
        var log = new RecordedLog();
        await using var host = Host(whenARentalIsStored: () => throw new IOException("injected"),
            configure: b => b.ConfigureTestServices(services => services.AddSingleton<ILoggerFactory>(log)));
        using var client = host.CreateClient();

        var failure = await SendAsync(client, Rentals, await RentalRequestAsync());

        failure.Answer.AssertShape(HttpStatusCode.InternalServerError);
        Assert.DoesNotContain("injected", failure.ToString());
        // the object mapper writes an error of its own for the command that failed
        var error = Assert.Single(log.Entries, e => e.Category == typeof(ErrorHandlingMiddleware).FullName);
        Assert.Equal(LogLevel.Error, error.Level);
        Assert.NotNull(error.Exception?.StackTrace);
        Assert.DoesNotContain(log.Entries, e => e.Category == typeof(RentalService).FullName);
        Assert.Empty(await KeysAsync());
        Assert.Equal(0, await RentalsAsync());
    }

    [Fact]
    public async Task The_same_key_on_two_addresses_is_two_keys()
    {
        var one = (await SendAsync(api.Client, Rentals, await RentalRequestAsync(1), key: null)).Answer.Id;
        var two = (await SendAsync(api.Person(2), Rentals, await RentalRequestAsync(2), key: null)).Answer.Id;

        var first = await SendAsync(api.Client, $"{Rentals}/{one}/return", new { returnDate = "2030-06-18" });
        var second = await SendAsync(api.Person(2), $"{Rentals}/{two}/return", new { returnDate = "2030-06-18" });

        Assert.Equal((HttpStatusCode.OK, one, null), (first.Status, first.Answer.Id, first.Replayed));
        Assert.Equal((HttpStatusCode.OK, two, null), (second.Status, second.Answer.Id, second.Replayed));
        Assert.Equal(2, (await KeysAsync()).Count);
    }

    /// <summary>Bruno returned his rental, and Ana sends the same request, with the same key, body and address.</summary>
    [Fact]
    public async Task A_key_gives_the_answer_of_another_person_to_nobody()
    {
        using var ana = api.DriverNumber(1);
        using var bruno = api.DriverNumber(2);
        var rental = (await SendAsync(bruno, Rentals, await RentalRequestAsync(2), key: null)).Answer.Id;
        var path = $"{Rentals}/{rental}/return";
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(bruno, path, new { returnDate = "2030-06-18" })).Status);

        var ofAna = await SendAsync(ana, path, new { returnDate = "2030-06-18" });

        ofAna.Answer.AssertNotFound("Rental not found");
        Assert.Null(ofAna.Replayed);
    }

    [Fact]
    public async Task Two_people_rent_with_the_same_key()
    {
        var first = await SendAsync(api.Client, Rentals, await RentalRequestAsync(1));
        var second = await SendAsync(api.Person(2), Rentals, await RentalRequestAsync(2));

        first.Answer.AssertCreated();
        second.Answer.AssertCreated();
        Assert.Null(second.Replayed);
        Assert.Equal(2, await RentalsAsync());
    }

    /// <summary>The scope of before #29 had the method and the address, and no person.</summary>
    [Fact]
    public async Task An_answer_kept_with_no_person_is_not_replayed_and_the_rule_refuses_the_repetition()
    {
        var body = await RentalRequestAsync();
        var rental = await SendAsync(api.Client, Rentals, body);
        rental.Answer.AssertCreated();
        await KeepAsBeforeAsync($"POST {Rentals}");

        (await SendAsync(api.Client, Rentals, body)).Answer.AssertRefused("Driver already has an active rental");

        var path = $"{Rentals}/{rental.Answer.Id}/return";
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(api.Client, path, new { returnDate = "2030-06-18" }, key: "of the return")).Status);
        await KeepAsBeforeAsync($"POST {path}", "of the return");

        (await SendAsync(api.Client, path, new { returnDate = "2030-06-18" }, key: "of the return")).Answer.AssertRefused("Rental is not active");
        Assert.Equal(1, await RentalsAsync());
    }

    private Task<int> KeepAsBeforeAsync(string address, string key = Key)
    {
        var scope = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(address)));
        return api.OnDatabaseAsync(db => db.IdempotencyKeys.Where(r => r.Key == key).ExecuteUpdateAsync(set => set.SetProperty(r => r.Scope, scope)));
    }

    [Fact]
    public async Task A_refusal_for_not_being_registered_is_kept_under_its_key()
    {
        using var bruno = api.DriverNumber(2);
        var body = new { motorcycleId = (await api.Client.RegisterMotorcycleAsync()).Id, plan = "Days7" };
        var first = await SendAsync(bruno, Rentals, body);
        first.Answer.AssertRefused("Register as a driver before renting");
        (await bruno.SignUpWithPhotoAsync()).AssertCreated();

        AssertReplayOf(first, await SendAsync(bruno, Rentals, body));
        (await SendAsync(bruno, Rentals, body, key: "a new one")).Answer.AssertCreated();
    }

    /// <summary>Also what a client that lost the answer finds: the same refusal with the key, and judged again with none.</summary>
    [Fact]
    public async Task A_refusal_for_the_missing_photo_is_kept_under_its_key()
    {
        const string noPhoto = "The photo of your driving licence was not received. Send it before renting";
        var driver = await api.Client.SignUpDriverAsync();
        var body = new { motorcycleId = (await api.Client.RegisterMotorcycleAsync()).Id, plan = "Days7" };
        var first = await SendAsync(api.Client, Rentals, body);
        first.Answer.AssertRefused(noPhoto);
        AssertReplayOf(first, await SendAsync(api.Client, Rentals, body));
        var withNoKey = await SendAsync(api.Client, Rentals, body, key: null);
        withNoKey.Answer.AssertRefused(noPhoto);
        Assert.Null(withNoKey.Replayed);
        await api.Client.SendPhotoAsync(driver.Id);

        AssertReplayOf(first, await SendAsync(api.Client, Rentals, body));
        Assert.Equal(0, await RentalsAsync());
        (await SendAsync(api.Client, Rentals, body, key: "a new one")).Answer.AssertCreated();
        Assert.Equal(1, await RentalsAsync());
    }

    /// <summary>On the real web server: the one of the tests in memory drops an empty header.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("a\tb")]
    [InlineData("256")]
    public async Task A_malformed_key_is_refused_and_nothing_runs(string key)
    {
        await using var host = Host().OnTheWebServer();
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
        await using var host = Host(whenARentalIsStored: held.HoldAsync,
            configure: b => b.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new SeesTheClientLeave(held.ClientGone)))).OnTheWebServer();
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

    [Fact]
    public async Task With_no_worker_a_request_with_a_new_key_removes_the_expired_ones()
    {
        var clock = new MovableClock();
        await using var host = Host(clock);
        using var client = host.CreateClient();
        await SeedExpiredKeyAsync(clock);

        var answer = await SendAsync(client, Rentals, await RentalRequestAsync());

        Assert.Equal(HttpStatusCode.Created, answer.Status);
        await UntilRemovedAsync("old");
        Assert.True(await HasKeyAsync(Key));
    }

    [Fact]
    public async Task A_request_removes_no_more_than_100_expired_keys_the_oldest_first_and_the_next_one_the_rest()
    {
        var clock = new MovableClock();
        await using var host = Host(clock);
        using var client = host.CreateClient();
        var now = clock.Now.UtcDateTime;
        // all expired long ago; the lower the number, the older
        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlAsync($"""
            INSERT INTO "IdempotencyKeys" ("Id", "Scope", "Key", "RequestHash", "ClaimedAt", "ExpiresAt")
            SELECT gen_random_uuid(), 'old', 'old ' || lpad(i::text, 3, '0'), 'hash', {now.AddDays(-10)},
                {now.AddDays(-5)} + i * interval '1 minute'
            FROM generate_series(0, 149) i
            """));
        Task<List<string>> OldKeysAsync() => api.OnDatabaseAsync(db =>
            db.IdempotencyKeys.Where(r => r.Scope == "old").Select(r => r.Key).Order().ToListAsync());

        await StartARemovalAsync(client, "first");
        // one statement: once any is gone, the whole round is
        await Eventually.TrueAsync(async () => (await OldKeysAsync()).Count < 150, "the first removal ran");

        Assert.Equal(Enumerable.Range(100, 50).Select(i => $"old {i:000}"), await OldKeysAsync());

        await StartARemovalAsync(client, "second");
        await Eventually.TrueAsync(async () => (await OldKeysAsync()).Count == 0, "the second removal removes the rest");
    }

    [Fact]
    public async Task After_a_removal_a_valid_key_repeats_the_first_answer_and_an_expired_one_runs_again()
    {
        var clock = new MovableClock();
        await using var host = Host(clock);
        using var client = host.CreateClient();
        var rental = await RentalRequestAsync();
        var first = await SendAsync(client, Rentals, rental);

        await SeedExpiredKeyAsync(clock);
        await StartARemovalAsync(client, "another");
        await UntilRemovedAsync("old");
        AssertReplayOf(first, await SendAsync(client, Rentals, rental));

        clock.Now = clock.Now.AddHours(49);
        await StartARemovalAsync(client, "one more");
        await UntilRemovedAsync(Key);
        var again = await SendAsync(client, Rentals, rental);

        again.Answer.AssertRefused("Driver already has an active rental");
        Assert.Null(again.Replayed);
        Assert.Equal(1, await RentalsAsync());
    }

    [Fact]
    public async Task An_operation_slower_than_its_claim_keeps_its_answer_when_a_removal_runs_in_between()
    {
        var clock = new MovableClock();
        var held = new Held();
        await using var host = Host(clock, held.HoldAsync);
        using var client = host.CreateClient();
        var rental = await RentalRequestAsync();
        var slow = SendAsync(client, Rentals, rental);
        await held.Reached;

        clock.Now = clock.Now.AddSeconds(61);
        await SeedExpiredKeyAsync(clock);
        await StartARemovalAsync(client, "another");
        await UntilRemovedAsync("old");
        held.Release();
        var first = await slow;

        Assert.Equal(HttpStatusCode.Created, first.Status);
        AssertReplayOf(first, await SendAsync(client, Rentals, rental));
    }

    [Fact]
    public async Task When_the_removal_fails_the_answer_is_the_same_and_a_later_request_removes()
    {
        var clock = new MovableClock();
        var fails = true;
        var attempts = 0;
        var log = new RecordedLog();
        var failing = OnKeys(_ =>
        {
            Interlocked.Increment(ref attempts);
            return fails ? throw new IOException("the removal") : Task.CompletedTask;
        });
        await using var host = Host(clock, configure: b =>
        {
            failing(b);
            b.ConfigureTestServices(services => services.AddSingleton<ILoggerFactory>(log));
        });
        using var client = host.CreateClient();
        var rental = await RentalRequestAsync();
        await SeedExpiredKeyAsync(clock);

        var first = await SendAsync(client, Rentals, rental);

        Assert.Equal(HttpStatusCode.Created, first.Status);
        AssertReplayOf(first, await SendAsync(client, Rentals, rental));
        await Eventually.TrueAsync(() => Task.FromResult(Volatile.Read(ref attempts) == 1), "one removal tried");
        Assert.True(await HasKeyAsync("old"));
        await Eventually.TrueAsync(() => Task.FromResult(log.Entries.Any(entry =>
                entry.Level == LogLevel.Warning && entry.Exception is IOException && entry.Category.EndsWith("IdempotencyMiddleware", StringComparison.Ordinal))),
            "the failure is a warning of the middleware");

        fails = false;
        await StartARemovalAsync(client, "another");
        await UntilRemovedAsync("old");
    }

    [Fact]
    public async Task A_removal_that_never_ends_holds_no_answer_and_gives_up_after_its_limit()
    {
        var clock = new MovableClock();
        var gaveUp = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = Host(clock, configure: OnKeys(async cancellationToken =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(60), cancellationToken);
            }
            finally
            {
                gaveUp.TrySetResult();
            }
        })).OnTheWebServer();
        using var client = host.CreateClient();
        var rental = await RentalRequestAsync();
        await SeedExpiredKeyAsync(clock);

        var first = await SendAsync(client, Rentals, rental);

        Assert.Equal(HttpStatusCode.Created, first.Status);
        Assert.False(gaveUp.Task.IsCompleted, "the answer waited for the removal");
        AssertReplayOf(first, await SendAsync(client, Rentals, rental));
        await gaveUp.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.True(await HasKeyAsync("old"));
    }
}
