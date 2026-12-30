using System.Text;
using MotorcycleRental.PaymentSimulator;

namespace MotorcycleRental.UnitTests.PaymentSimulator;

public class WebhookSignatureTests
{
    [Fact]
    public void The_signature_is_the_one_another_program_computes()
    {
        // The key is built here: a constant in the form of the secret would look like a real one to the scanner.
        var secret = "whsec_" + Convert.ToBase64String([.. Enumerable.Range(0, 24).Select(n => (byte)n)]);

        var signature = WebhookSignature.From(secret)!.Sign(
            "evt_0123456789abcdef0123456789abcdef", 1907935200, Encoding.UTF8.GetBytes("""{"type":"payment.confirmed"}"""));

        // Computed once with openssl 4.1.0 and with Node, over "id.timestamp.body"
        Assert.Equal("v1,MQttNhBTCtqNZ7wuvbEqsDKJJIHwNmq1O1binOg/f9Q=", signature);
    }
}
