using System.Data.Common;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What the provider receives, and what is stored, when something fails (S15 to S25 of the plan of #68).</summary>
[Collection(ApiCollection.Name)]
public class PaymentWebhookFailureTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private async Task<Guid> WaitingAsync() => Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));

    /// <summary>An event with the time of now, for a host with the clock of the system.</summary>
    private Task<Answer> SendAsync(HttpClient client, Guid rental, string id = "evt_a") =>
        api.SendEventAsync(SignedEvents.Paid(rental), id, Now, client);

    private static void AssertAcknowledged(Answer answer) => Assert.True(answer.Status == HttpStatusCode.NoContent, $"204 expected: {answer}");

    private static void AssertFailed(Answer answer) =>
        answer.AssertProblem(HttpStatusCode.InternalServerError, "An error occurred while processing your request");

    private async Task AssertStoredAsync(Guid rental, PaymentStatus status, string? eventId)
    {
        var stored = await api.PaymentOfAsync(rental);
        Assert.Equal((status, eventId, eventId is not null), (stored.Status, stored.EventId, stored.ConfirmedAt is not null));
    }

    [Fact]
    public async Task With_the_database_out_the_event_is_answered_500_and_paid_when_it_is_sent_again()
    {
        var database = new NpgsqlConnectionStringBuilder(api.ConnectionString);
        using var door = new DatabaseDoor(database.Host!, database.Port);
        (database.Host, database.Port, database.Timeout) = ("127.0.0.1", door.Port, 2);
        await using var host = api.NewHost(b => b.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString));
        using var client = host.CreateClient().SignIn(null);
        var rental = await WaitingAsync();

        door.Shut(Outage.Closed);
        AssertFailed(await SendAsync(client, rental));
        await AssertStoredAsync(rental, PaymentStatus.Waiting, null);

        door.Open();
        AssertAcknowledged(await SendAsync(client, rental));
        await AssertStoredAsync(rental, PaymentStatus.Paid, "evt_a");
    }

    [Fact]
    public async Task A_confirmation_whose_answer_was_lost_is_acknowledged_when_repeated()
    {
        var lost = new FirstConfirmationAnswerIsLost();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(lost))));
        using var client = host.CreateClient().SignIn(null);
        var rental = await WaitingAsync();

        AssertFailed(await SendAsync(client, rental));
        Assert.True(lost.Lost, "The failure was not injected");
        var paid = await api.PaymentOfAsync(rental);
        Assert.Equal((PaymentStatus.Paid, "evt_a"), (paid.Status, paid.EventId));

        AssertAcknowledged(await SendAsync(client, rental, "evt_b"));
        var stored = await api.PaymentOfAsync(rental);
        Assert.Equal(("evt_a", paid.ConfirmedAt), (stored.EventId, stored.ConfirmedAt));
    }

    /// <summary>The statement was done, and the connection dropped before its answer.</summary>
    private sealed class FirstConfirmationAnswerIsLost : DbCommandInterceptor
    {
        public bool Lost { get; private set; }

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (Lost || !command.CommandText.StartsWith("UPDATE \"Payments\"", StringComparison.Ordinal)) return ValueTask.FromResult(result);

            Lost = true;
            throw new NpgsqlException("The connection was dropped", new TimeoutException("No answer in time"));
        }
    }

    private Task<HeldTransaction> HoldAsync(Func<IPaymentRepository, Task> work) => HeldTransaction.StartAsync(api, db => work(new PaymentRepository(db)));

    [Theory]
    [InlineData("another event", true, "evt_other")]
    [InlineData("another event", false, "evt_a")]
    [InlineData("the worker", true, "evt_a")]
    [InlineData("the worker", false, "evt_a")]
    public async Task An_event_waits_for_the_transaction_that_holds_the_payment(string holder, bool committed, string paidBy)
    {
        var rental = await WaitingAsync();
        await using var other = await HoldAsync(p => holder == "the worker"
            ? p.RecordAcceptedAsync(new ClaimedCharge(rental, 21000, 1, DateTime.UtcNow), DateTime.UtcNow, DateTime.UtcNow.AddHours(1))
            : p.ConfirmAsync(rental, 21000, "evt_other", DateTime.UtcNow));

        var answer = api.SendEventAsync(SignedEvents.Paid(rental));
        await api.UntilWaitingForALockAsync();
        Assert.False(answer.IsCompleted);
        if (committed) await other.CommitAsync();
        else await other.DisposeAsync();

        AssertAcknowledged(await answer);
        await AssertStoredAsync(rental, PaymentStatus.Paid, paidBy);
        await api.AssertNothingLeftOpenAsync();
    }

    [Fact]
    public async Task A_payment_never_released_ends_in_500_and_is_paid_after_the_release()
    {
        await using var host = api.NewHost(b => b.UseSetting("ConnectionStrings:DefaultConnection", api.ConnectionString + ";Command Timeout=1"));
        using var client = host.CreateClient().SignIn(null);
        var rental = await WaitingAsync();

        await using (await HoldAsync(p => p.ConfirmAsync(rental, 21000, "evt_other", DateTime.UtcNow)))
        {
            AssertFailed(await SendAsync(client, rental));
            await AssertStoredAsync(rental, PaymentStatus.Waiting, null);
        }

        AssertAcknowledged(await SendAsync(client, rental));
        await AssertStoredAsync(rental, PaymentStatus.Paid, "evt_a");
        await api.AssertNothingLeftOpenAsync();
    }

    [Fact]
    public async Task While_one_payment_is_held_another_rental_is_paid_and_both_are_read()
    {
        var rentals = await api.StoreChargesAsync(DateTime.UtcNow, DateTime.UtcNow);
        await using var held = await HoldAsync(p => p.ConfirmAsync(rentals[0], 21000, "evt_a", DateTime.UtcNow));

        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rentals[1]), "evt_b").WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        foreach (var (rental, status) in rentals.Zip(["Waiting", "Paid"]))
        {
            var read = await api.Client.ReadAsync($"/api/rentals/{rental}").WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(status, read.Data.GetProperty("paymentStatus").GetString());
        }

        // The worker, which writes the same row, waits for the event and then changes nothing
        var late = api.OnDatabaseAsync(db => new PaymentRepository(db).RecordRefusedAsync(new ClaimedCharge(rentals[0], 21000, 1, DateTime.UtcNow), "answered 422"));
        await api.UntilWaitingForALockAsync();
        await held.CommitAsync();
        await late;
        await AssertStoredAsync(rentals[0], PaymentStatus.Paid, "evt_a");
        Assert.Null((await api.PaymentOfAsync(rentals[0])).LastError);
    }

    [Fact]
    public async Task Over_the_limit_of_requests_the_event_is_told_when_to_come_back()
    {
        await using var host = api.NewHost(b => b.UseSetting("RateLimit:PermitsPerMinute", "1").UseSetting("RateLimit:WindowSeconds", "3"));
        using var client = host.CreateClient().SignIn(null);
        var rental = await WaitingAsync();
        AssertAcknowledged(await api.SendEventAsync("""{"type":"another"}""", time: Now, client: client));

        using (var refused = await client.SendAsync(api.EventRequest(SignedEvents.Paid(rental), time: Now), TestContext.Current.CancellationToken))
        {
            Assert.Equal((HttpStatusCode.TooManyRequests, TimeSpan.FromSeconds(3)), (refused.StatusCode, refused.Headers.RetryAfter?.Delta));
        }
        await AssertStoredAsync(rental, PaymentStatus.Waiting, null);

        await Eventually.TrueAsync(async () => (await SendAsync(client, rental)).Status == HttpStatusCode.NoContent, "served after the window");
        await AssertStoredAsync(rental, PaymentStatus.Paid, "evt_a");
    }

    [Fact]
    public async Task An_event_over_the_limit_of_size_is_answered_413()
    {
        var rental = await WaitingAsync();
        var body = SignedEvents.Paid(rental) + new string(' ', 65536);
        var chunked = api.EventRequest(body);
        chunked.Content = new RequestLimitTests.ChunkedContent(chunked.Content!);

        foreach (var request in new[] { api.EventRequest(body), chunked })
        {
            (await api.SendAsync(request)).AssertProblem(HttpStatusCode.RequestEntityTooLarge, "The request body is too large");
        }

        await AssertStoredAsync(rental, PaymentStatus.Waiting, null);
    }

    /// <summary>What was sent is a whole event and well signed, so only its missing end can stop it.</summary>
    [Theory]
    [InlineData("Content-Length")]
    [InlineData("Transfer-Encoding")]
    public async Task A_body_cut_in_the_middle_changes_nothing_and_the_next_attempt_is_served(string how)
    {
        var runs = new TellsHowTheFirstRequestRuns();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(runs))).OnTheWebServer();
        using var client = host.CreateClient().SignIn(null);
        var rental = await WaitingAsync();
        var (body, time) = (SignedEvents.Paid(rental), $"{Now}");

        using (var socket = new TcpClient())
        {
            await socket.ConnectAsync("127.0.0.1", client.BaseAddress!.Port, TestContext.Current.CancellationToken);
            var framed = how == "Content-Length"
                ? $"Content-Length: {body.Length + 1}\r\n\r\n{body}"
                : $"Transfer-Encoding: chunked\r\n\r\n{body.Length:x}\r\n{body}\r\n";
            await socket.GetStream().WriteAsync(Encoding.ASCII.GetBytes($"POST {SignedEvents.Address} HTTP/1.1\r\nHost: localhost\r\nwebhook-id: evt_a\r\n"
                + $"webhook-timestamp: {time}\r\nwebhook-signature: {SignedEvents.Sign(api.WebhookSecret, "evt_a", time, body)}\r\n{framed}"), TestContext.Current.CancellationToken);
            await runs.Read(body.Length).WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
            Assert.False(runs.Ended.IsCompleted);
        }

        // Nobody is there to read an answer, so which one it was is not promised
        await runs.Ended.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        await AssertStoredAsync(rental, PaymentStatus.Waiting, null);

        AssertAcknowledged(await SendAsync(client, rental));
        await AssertStoredAsync(rental, PaymentStatus.Paid, "evt_a");
    }

    /// <summary>
    /// Outside the pipeline of the API: tells when the API has read this much of the first body, and when the request
    /// ended, which is some time after its client left.
    /// </summary>
    private sealed class TellsHowTheFirstRequestRuns : IStartupFilter
    {
        private readonly TaskCompletionSource _read = new(TaskCreationOptions.RunContinuationsAsynchronously), _ended = new();
        private volatile int _expected = int.MaxValue;
        private int _soFar;

        public Task Ended => _ended.Task;

        public Task Read(int bytes)
        {
            _expected = bytes;
            Count(0);
            return _read.Task;
        }

        private void Count(int bytes)
        {
            if (Interlocked.Add(ref _soFar, bytes) >= _expected) _read.TrySetResult();
        }

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, rest) =>
            {
                context.Request.Body = new CountedBody(context.Request.Body, Count);
                try { await rest(context); }
                finally { _ended.TrySetResult(); }
            });
            next(app);
        };

        private sealed class CountedBody(Stream body, Action<int> count) : Stream
        {
            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                var read = await body.ReadAsync(buffer, cancellationToken);
                count(read);
                return read;
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }

    [Theory]
    [InlineData("Payments:Webhook:Secret", "whsec_short")]
    [InlineData("Payments:Webhook:ToleranceSeconds", "0")]
    public async Task A_wrong_setting_stops_the_start_of_the_API(string setting, string value)
    {
        await using var host = api.NewHost(b => b.UseSetting(setting, value));

        var stopped = Assert.Throws<InvalidOperationException>(host.CreateClient);

        Assert.Contains(setting, stopped.Message);
        if (setting.EndsWith("Secret", StringComparison.Ordinal)) Assert.DoesNotContain(value, stopped.Message);
    }

    [Fact]
    public async Task With_no_secret_the_address_does_not_exist()
    {
        var log = new RecordedLog();
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("Payments:Webhook:Secret", "");
            b.ConfigureTestServices(services => services.AddSingleton<ILoggerFactory>(log));
        });
        using var nobody = host.CreateClient().SignIn(null);
        using var signedIn = host.CreateClient();
        var rental = await WaitingAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(nobody, rental)).Status);
        (await SendAsync(signedIn, rental)).AssertNotFound("There is nothing at this address");

        Assert.Equal(PaymentStatus.Waiting, (await api.PaymentOfAsync(rental)).Status);
        Assert.Contains("Payments:Webhook:Secret", Assert.Single(log.Entries, e => e.Level == LogLevel.Warning).Text);
    }
}
