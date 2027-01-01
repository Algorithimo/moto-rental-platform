using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>What is done with each event, and what the log tells of it. True is an event that needs no other delivery.</summary>
public class PaymentEventReceiverTests : IDisposable
{
    private const string Rental = "3f2504e0-4f89-11d3-9a0c-0305e82c3301";
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);
    private static readonly FixedClock Now = FixedClock.On(2030, 6, 10);

    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly RecordingLogger<PaymentEventReceiver> _log = new();

    private Task<bool> ReceiveAsync(string body, string id = "evt_1", int secondsAgo = 0, byte[]? key = null)
    {
        var time = Now.GetUtcNow().ToUnixTimeSeconds() - secondsAgo;
        var bytes = Encoding.UTF8.GetBytes(body);
        byte[] signed = [.. Encoding.UTF8.GetBytes($"{id}.{time}."), .. bytes];
        var signature = "v1," + Convert.ToBase64String(HMACSHA256.HashData(key ?? Key, signed));
        var receiver = new PaymentEventReceiver(new WebhookVerifier(new WebhookSettings { Key = Key }, Now), _unitOfWork, Now, _log);
        return receiver.ReceiveAsync(id, $"{time}", signature, bytes);
    }

    private static string Confirmed(string rental = $"\"{Rental}\"", string amount = "21000", string currency = "\"BRL\"") =>
        $$$"""{"type":"payment.confirmed","timestamp":"2030-06-10T12:00:00Z","data":{"rentalId":{{{rental}}},"amountInCents":{{{amount}}},"currency":{{{currency}}},"simulated":true}}""";

    private string OnlyLine(LogLevel level)
    {
        var entry = Assert.Single(_log.Entries);
        Assert.Equal((level, null), (entry.Level, entry.Exception));
        return entry.Text;
    }

    [Theory]
    [InlineData(ConfirmationOutcome.PaidNow)]
    [InlineData(ConfirmationOutcome.AlreadyPaid)]
    public async Task A_good_event_confirms_the_payment_at_the_time_of_the_platform(ConfirmationOutcome outcome)
    {
        _unitOfWork.Payments.Confirmation = new PaymentConfirmation(outcome, 21000);

        Assert.True(await ReceiveAsync(Confirmed(), secondsAgo: 60));

        Assert.Equal((Guid.Parse(Rental), 21000, "evt_1", Now.GetUtcNow().UtcDateTime), Assert.Single(_unitOfWork.Payments.Confirmed));
        var line = OnlyLine(LogLevel.Information);
        Assert.Contains(Rental, line);
        Assert.Contains("evt_1", line);
    }

    [Theory]
    [InlineData("""{"type":"payment.refused","data":{"rentalId":7}}""")]
    [InlineData("""{"type":"payment.refused","data":null}""")]
    [InlineData("""{"type":"payment.refused"}""")]
    [InlineData("""{"type":"payment.confirmed\u0000\nDriver created"}""")]
    public async Task A_kind_that_is_not_known_is_acknowledged_and_ignored(string body)
    {
        Assert.True(await ReceiveAsync(body));

        Assert.Empty(_unitOfWork.Payments.Confirmed);
        Assert.DoesNotContain(OnlyLine(LogLevel.Information), char.IsControl);
    }

    [Fact]
    public async Task An_event_of_no_payment_is_acknowledged_with_a_warning_that_names_the_rental()
    {
        _unitOfWork.Payments.Confirmation = new PaymentConfirmation(ConfirmationOutcome.NoPayment);

        Assert.True(await ReceiveAsync(Confirmed()));

        Assert.Contains(Rental, OnlyLine(LogLevel.Warning));
    }

    [Theory]
    [InlineData("20999", "\"BRL\"", "20999 BRL")]
    [InlineData("21000", "\"USD\"", "21000 USD")]
    [InlineData("21000", "\"brl\\n\\u0000\"", "21000 brl")]
    public async Task Another_amount_or_currency_is_acknowledged_and_is_an_error_with_the_two_amounts(string amount, string currency, string told)
    {
        _unitOfWork.Payments.Confirmation = new PaymentConfirmation(ConfirmationOutcome.AnotherAmount, 21000);

        Assert.True(await ReceiveAsync(Confirmed(amount: amount, currency: currency)));

        // The number is right in another currency, and the database must not be asked to pay it
        var asked = Assert.Single(_unitOfWork.Payments.Confirmed).AmountInCents;
        Assert.NotEqual(21000, asked);
        var line = OnlyLine(LogLevel.Error);
        Assert.Contains(told, line);
        Assert.Contains("21000 BRL", line);
        Assert.DoesNotContain(line, char.IsControl);
    }

    public static TheoryData<string> Unreadable => new()
    {
        "", "not json", "[]", "null", "7", "{}", """{"type":null}""", """{"type":7}""", """{"type":"payment.confirmed"}""",
        """{"type":"payment.confirmed","data":null}""", """{"type":"payment.confirmed","data":[]}""", """{"type":"\ud800"}""",
        """{"type":"payment.confirmed","data":{"amountInCents":21000,"currency":"BRL"}}""",
        """{"type":"payment.confirmed","data":{"rentalId":"3f2504e0-4f89-11d3-9a0c-0305e82c3301","currency":"BRL"}}""",
        """{"type":"payment.confirmed","data":{"rentalId":"3f2504e0-4f89-11d3-9a0c-0305e82c3301","amountInCents":21000}}""",
        Confirmed(rental: "\"R1\""), Confirmed(rental: "7"), Confirmed(rental: "null"), Confirmed(amount: "\"21000\""), Confirmed(amount: "210.5"),
        Confirmed(amount: "99999999999999999999"), Confirmed(amount: "null"), Confirmed(currency: "7"), Confirmed(currency: "null")
    };

    [Theory]
    [MemberData(nameof(Unreadable))]
    public async Task A_body_that_cannot_be_read_is_acknowledged_with_an_error_that_does_not_tell_it(string body)
    {
        Assert.True(await ReceiveAsync(body, id: "evt_unreadable"));

        Assert.Empty(_unitOfWork.Payments.Confirmed);
        var line = OnlyLine(LogLevel.Error);
        Assert.Contains("evt_unreadable", line);
        if (body.Length > 1) Assert.DoesNotContain(body, line);
        Assert.DoesNotContain("21000", line);
    }

    [Theory]
    [InlineData(true, "signature")]
    [InlineData(false, "time")]
    public async Task A_refused_event_says_signature_or_time_and_neither_secret_nor_body(bool anotherKey, string told)
    {
        Assert.False(await ReceiveAsync(Confirmed(), id: "evt_1\r\nforged", secondsAgo: anotherKey ? 0 : 301, key: anotherKey ? new byte[32] : null));

        Assert.Empty(_unitOfWork.Payments.Confirmed);
        var line = OnlyLine(LogLevel.Warning);
        Assert.Contains($"its {told} is not valid", line);
        Assert.DoesNotContain(Rental, line);
        Assert.DoesNotContain(Convert.ToBase64String(Key), line);
        Assert.DoesNotContain(line, char.IsControl);
    }
}
