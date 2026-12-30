using System.Security.Cryptography;
using System.Text;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>What is believed of an event before its body is read (S7, S8 and S10 of the plan of #68).</summary>
public class WebhookVerifierTests
{
    // Built here: a constant in the form of the secret would look like a real one to the scanner
    private static readonly byte[] Key = [.. Enumerable.Range(0, 32).Select(n => (byte)(n * 7))];
    private static readonly FixedClock Now = FixedClock.On(2030, 6, 10);

    private const string Id = "evt_1";
    private const string Time = "1907323200"; // 2030-06-10T12:00:00Z
    private const string Body = """{"type":"payment.confirmed","data":{"rentalId":"3f2504e0-4f89-11d3-9a0c-0305e82c3301","amountInCents":21000,"currency":"BRL"}}""";

    // Computed once with openssl 4.1.0 and with Node, over "id.timestamp.body"
    private const string Signature = "v1,vOd+Fs6E0bHigBoCptp35jbDYh6g1ULzMfVSC/e6rh4=";

    private static WebhookCheck Check(string id = Id, string time = Time, string? signature = Signature, string body = Body) =>
        new WebhookVerifier(new WebhookSettings { Key = Key }, Now).Check(id, time, signature ?? Sign(id, time), Encoding.UTF8.GetBytes(body));

    private static string Sign(string id, string time) =>
        "v1," + Convert.ToBase64String(HMACSHA256.HashData(Key, Encoding.UTF8.GetBytes($"{id}.{time}.{Body}")));

    [Fact]
    public void An_event_signed_with_the_secret_and_the_time_of_now_is_accepted()
    {
        Assert.Equal(WebhookCheck.Good, Check());
    }

    [Fact]
    public void A_change_in_the_body_the_id_or_the_time_is_refused_by_its_signature()
    {
        Assert.Equal(WebhookCheck.WrongSignature, Check(body: Body.Replace("21000", "21001")));
        Assert.Equal(WebhookCheck.WrongSignature, Check(id: "evt_2"));
        Assert.Equal(WebhookCheck.WrongSignature, Check(time: "1907323201"));
        // Neither good: the signature is what is told
        Assert.Equal(WebhookCheck.WrongSignature, Check(time: "1"));
    }

    [Theory]
    [InlineData("", Time, null, WebhookCheck.WrongSignature)]
    [InlineData("evt.1", Time, null, WebhookCheck.WrongSignature)]
    [InlineData(Id, Time, "", WebhookCheck.WrongSignature)]
    [InlineData(Id, Time, "v1", WebhookCheck.WrongSignature)]
    [InlineData(Id, Time, "v1,", WebhookCheck.WrongSignature)]
    [InlineData(Id, Time, "v1,not base64!", WebhookCheck.WrongSignature)]
    [InlineData(Id, "", null, WebhookCheck.WrongTime)]
    [InlineData(Id, "now", null, WebhookCheck.WrongTime)]
    [InlineData(Id, "-1907323200", null, WebhookCheck.WrongTime)]
    [InlineData(Id, "1907323200.5", null, WebhookCheck.WrongTime)]
    [InlineData(Id, "9223372036854775807", null, WebhookCheck.WrongTime)]
    [InlineData(Id, "190732320019073232001907323200", null, WebhookCheck.WrongTime)]
    public void A_missing_or_malformed_header_is_refused_and_does_not_throw(string id, string time, string? signature, WebhookCheck expected)
    {
        // With no signature given, it is the good one of what is sent
        Assert.Equal(expected, Check(id, time, signature));
    }

    [Fact]
    public void A_signature_of_another_version_is_refused()
    {
        Assert.Equal(WebhookCheck.WrongSignature, Check(signature: "v2" + Signature[2..]));
    }

    [Theory]
    [InlineData(299, WebhookCheck.Good)]
    [InlineData(300, WebhookCheck.Good)]
    [InlineData(301, WebhookCheck.WrongTime)]
    public void The_tolerance_is_inclusive_on_both_sides(int seconds, WebhookCheck expected)
    {
        var now = Now.GetUtcNow().ToUnixTimeSeconds();

        Assert.Equal(expected, Check(time: $"{now - seconds}", signature: null));
        Assert.Equal(expected, Check(time: $"{now + seconds}", signature: null));
    }

    [Fact]
    public void One_good_signature_among_several_is_enough()
    {
        var another = "v1," + Convert.ToBase64String(new byte[32]);

        Assert.Equal(WebhookCheck.Good, Check(signature: $"{another} {Signature}"));
        Assert.Equal(WebhookCheck.Good, Check(signature: $"{Signature} v2,something"));
        Assert.Equal(WebhookCheck.WrongSignature, Check(signature: $"{another} {another}"));
    }
}
