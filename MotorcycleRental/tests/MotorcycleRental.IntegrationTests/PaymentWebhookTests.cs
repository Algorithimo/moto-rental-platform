using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The events of the payment provider, by the API and to the row (S1 to S13 of the plan of #68). Each payment is of
/// 210.00, and the clock of the API is the one of the suite.
/// </summary>
[Collection(ApiCollection.Name)]
public class PaymentWebhookTests(ApiFixture api) : IAsyncLifetime
{
    private const string Refusal = "The event was refused: its signature or its time is not valid";
    private static readonly DateTime Now = DateTimeOffset.FromUnixTimeSeconds(SignedEvents.Now).UtcDateTime;

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<Guid> WaitingAsync() => Assert.Single(await api.StoreChargesAsync(Now));

    private static void AssertAcknowledged(Answer answer) => Assert.True(answer.Status == HttpStatusCode.NoContent, $"204 expected: {answer}");

    private async Task AssertPaidByAsync(Guid rental, string eventId)
    {
        var stored = await api.PaymentOfAsync(rental);
        Assert.Equal((PaymentStatus.Paid, eventId, Now), (stored.Status, stored.EventId, stored.ConfirmedAt));
    }

    /// <summary>Every row of the table, whole.</summary>
    private Task<List<string>> RowsAsync() => api.OnDatabaseAsync(db => db.Database
        .SqlQuery<string>($"""SELECT to_jsonb(p)::text AS "Value" FROM "Payments" p ORDER BY "RentalId" """)
        .ToListAsync(TestContext.Current.CancellationToken));

    [Fact]
    public async Task A_signed_event_marks_the_rental_as_paid()
    {
        var rental = await WaitingAsync();

        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rental)));

        await AssertPaidByAsync(rental, "evt_a");
        Assert.Equal(RentalStatus.Completed, await api.OnDatabaseAsync(db => db.Rentals.Where(r => r.Id == rental).Select(r => r.Status).SingleAsync()));
    }

    [Fact]
    public async Task A_refused_payment_is_paid_by_a_good_event()
    {
        var rental = await WaitingAsync();
        await api.OnDatabaseAsync(db => new PaymentRepository(db).RecordRefusedAsync(new ClaimedCharge(rental, 21000, 1, Now), "answered 422"));

        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rental)));

        await AssertPaidByAsync(rental, "evt_a");
    }

    [Fact]
    public async Task The_same_event_again_changes_nothing()
    {
        var rental = await WaitingAsync();
        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rental)));
        var rows = await RowsAsync();

        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rental)));
        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rental), time: SignedEvents.Now - 299));

        Assert.Equal(rows, await RowsAsync());
        await AssertPaidByAsync(rental, "evt_a");
    }

    [Fact]
    public async Task One_event_delivered_many_times_at_the_same_moment_is_applied_once_and_all_are_acknowledged()
    {
        var log = new RecordedLog();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services => services.AddSingleton<ILoggerFactory>(log)));
        using var client = host.CreateClient().SignIn(null);
        var rental = await WaitingAsync();
        var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        var answers = await Together.RunAsync(Enumerable.Repeat(() => api.SendEventAsync(SignedEvents.Paid(rental), time: time, client: client), 12));

        Assert.All(answers, AssertAcknowledged);
        Assert.Equal((PaymentStatus.Paid, "evt_a"), ((await api.PaymentOfAsync(rental)).Status, (await api.PaymentOfAsync(rental)).EventId));
        // The number of rows each statement changed is what the log tells
        Assert.Single(log.Entries, e => e.Text.Contains("was paid, by the event"));
        Assert.Equal(11, log.Entries.Count(e => e.Text.Contains("was already paid when")));
    }

    [Fact]
    public async Task Another_event_of_a_paid_rental_changes_nothing()
    {
        var rental = await WaitingAsync();
        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rental), "evt_a"));
        var rows = await RowsAsync();

        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rental), "evt_b"));

        Assert.Equal(rows, await RowsAsync());
        await AssertPaidByAsync(rental, "evt_a");
    }

    private async Task AssertRefusedAsync(HttpRequestMessage request) =>
        (await api.SendAsync(request)).AssertProblem(HttpStatusCode.BadRequest, Refusal);

    [Fact]
    public async Task An_event_that_is_not_well_signed_is_refused_and_changes_nothing()
    {
        var rental = await WaitingAsync();
        var rows = await RowsAsync();
        var body = SignedEvents.Paid(rental);
        HttpRequestMessage With(string header, string? value, string? sent = null)
        {
            var request = api.EventRequest(body);
            if (sent is not null) request.Content = new StringContent(sent);
            request.Headers.Remove(header);
            if (value is not null) request.Headers.TryAddWithoutValidation(header, value);
            return request;
        }
        string Signature(string id, string secret) => SignedEvents.Sign(secret, id, $"{SignedEvents.Now}", body);
        var good = Signature("evt_a", api.WebhookSecret);

        await AssertRefusedAsync(With("webhook-signature", Signature("evt_a", SignedEvents.NewSecret())));
        await AssertRefusedAsync(With("webhook-signature", good, sent: body.Replace("21000", "21001")));
        await AssertRefusedAsync(With("webhook-id", "evt_b"));
        await AssertRefusedAsync(With("webhook-timestamp", $"{SignedEvents.Now + 1}"));
        await AssertRefusedAsync(With("webhook-signature", null));
        await AssertRefusedAsync(With("webhook-signature", "v1,not base64!"));
        await AssertRefusedAsync(With("webhook-signature", "v2" + good[2..]));
        await AssertRefusedAsync(With("webhook-id", null));

        // Well signed, with an id that could be read in two ways
        await AssertRefusedAsync(api.EventRequest(body, id: "evt.a"));

        Assert.Equal(rows, await RowsAsync());
        AssertAcknowledged(await api.SendAsync(With("webhook-signature", good)));
        await AssertPaidByAsync(rental, "evt_a");
    }

    [Fact]
    public async Task An_event_out_of_the_tolerance_is_refused_and_changes_nothing()
    {
        var rentals = await api.StoreChargesAsync(Now, Now);
        var rows = await RowsAsync();
        var body = SignedEvents.Paid(rentals[0]);

        await AssertRefusedAsync(api.EventRequest(body, time: SignedEvents.Now - 301));
        await AssertRefusedAsync(api.EventRequest(body, time: SignedEvents.Now + 301));
        foreach (var time in new[] { "", "now", new string('9', 30) })
        {
            var request = api.EventRequest(body);
            request.Headers.Remove("webhook-timestamp");
            request.Headers.Remove("webhook-signature");
            if (time.Length > 0) request.Headers.Add("webhook-timestamp", time);
            request.Headers.Add("webhook-signature", SignedEvents.Sign(api.WebhookSecret, "evt_a", time, body));
            await AssertRefusedAsync(request);
        }
        Assert.Equal(rows, await RowsAsync());

        // The same event, signed again with a time that is good: the two limits are inside
        AssertAcknowledged(await api.SendEventAsync(body, time: SignedEvents.Now - 300));
        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rentals[1]), time: SignedEvents.Now + 300));
        await AssertPaidByAsync(rentals[0], "evt_a");
        await AssertPaidByAsync(rentals[1], "evt_a");
    }

    [Fact]
    public async Task An_event_of_no_payment_is_acknowledged_and_changes_nothing()
    {
        var active = await api.RentForSevenDaysAsync();
        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(active)));
        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(Guid.NewGuid())));

        // As a rental returned before the platform charged
        Assert.Equal(HttpStatusCode.OK, (await api.Client.PostAsync($"/api/rentals/{active}/return", new { returnDate = "2030-06-18" })).Status);
        await api.OnDatabaseAsync(db => db.Payments.ExecuteDeleteAsync(TestContext.Current.CancellationToken));
        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(active)));

        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task An_event_of_another_amount_is_acknowledged_and_the_rental_still_waits()
    {
        var rental = await WaitingAsync();
        var rows = await RowsAsync();

        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rental, 20999)));
        AssertAcknowledged(await api.SendEventAsync(SignedEvents.Paid(rental, currency: "USD")));

        Assert.Equal(rows, await RowsAsync());
        // It goes on being asked for, as when no confirmation comes
        Assert.Equal(rental, Assert.Single(await api.OnDatabaseAsync(db =>
            new PaymentRepository(db).ClaimDueAsync(Now, Now.AddSeconds(15), 10, TestContext.Current.CancellationToken))).RentalId);
    }

    [Fact]
    public async Task A_body_that_cannot_be_read_is_acknowledged()
    {
        var rental = await WaitingAsync();
        var rows = await RowsAsync();

        foreach (var body in new[] { "", "not json", "{}", """{"type":"payment.confirmed","data":{"rentalId":"\u0000"}}""", """{"type":"another\u0000"}""" })
        {
            AssertAcknowledged(await api.SendEventAsync(body));
        }
        Assert.Equal(rows, await RowsAsync());

        // The type of the content is not looked at: the bytes are what is signed
        var asText = api.EventRequest(SignedEvents.Paid(rental));
        asText.Content!.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        AssertAcknowledged(await api.SendAsync(asText));
        await AssertPaidByAsync(rental, "evt_a");
    }
}
