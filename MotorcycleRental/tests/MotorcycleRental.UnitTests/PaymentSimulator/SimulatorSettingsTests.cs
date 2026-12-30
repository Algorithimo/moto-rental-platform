using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using MotorcycleRental.PaymentSimulator;

namespace MotorcycleRental.UnitTests.PaymentSimulator;

public class SimulatorSettingsTests
{
    private static Dictionary<string, string?> Good() => new()
    {
        ["Webhook:Url"] = "http://receiver.test/payments",
        ["Webhook:Secret"] = "whsec_" + Base64(24),
        ["Charges:Secret"] = "of the charges",
        ["Controls:Secret"] = "of the controls"
    };

    private static string Base64(int bytes) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));

    private static SimulatorSettings Read(Dictionary<string, string?> values) =>
        SimulatorSettings.Read(new ConfigurationBuilder().AddInMemoryCollection(values).Build());

    [Theory]
    [InlineData("Webhook:Url", null)]
    [InlineData("Webhook:Url", "/payments")]
    [InlineData("Webhook:Url", "ftp://receiver.test")]
    [InlineData("Webhook:Secret", null)]
    [InlineData("Webhook:Secret", "no-prefix")]
    [InlineData("Webhook:Secret", "whsec_not base64!")]
    [InlineData("Charges:Secret", null)]
    [InlineData("Charges:Secret", "  ")]
    [InlineData("Controls:Secret", null)]
    [InlineData("Webhook:ConfirmAfterSeconds", "-7.25")]
    [InlineData("Webhook:ConfirmAfterSeconds", "soon")]
    [InlineData("Webhook:TimeoutSeconds", "0")]
    [InlineData("Webhook:TimeoutSeconds", "NaN")]
    [InlineData("Webhook:TimeoutSeconds", "3601")]
    [InlineData("Webhook:FirstRetrySeconds", "0")]
    [InlineData("Webhook:Attempts", "0")]
    [InlineData("Webhook:Attempts", "2.5")]
    public void A_wrong_setting_stops_the_start_and_its_value_is_not_told(string setting, string? value)
    {
        AssertRefused(Good(), setting, value);
    }

    [Theory]
    [InlineData(23)]
    [InlineData(65)]
    public void The_secret_of_the_events_has_24_to_64_bytes(int bytes)
    {
        AssertRefused(Good(), "Webhook:Secret", "whsec_" + Base64(bytes));
    }

    [Theory]
    [InlineData("Charges:Secret", "Controls:Secret")]
    [InlineData("Charges:Secret", "Webhook:Secret")]
    [InlineData("Controls:Secret", "Webhook:Secret")]
    public void Two_equal_secrets_stop_the_start(string setting, string other)
    {
        var values = Good();
        AssertRefused(values, setting, values[other]);
    }

    private static void AssertRefused(Dictionary<string, string?> values, string setting, string? value)
    {
        values[setting] = value;

        var refusal = Assert.Throws<InvalidOperationException>(() => Read(values));

        Assert.Contains(setting, refusal.ToString());
        if (!string.IsNullOrWhiteSpace(value) && value != "0") Assert.DoesNotContain(value, refusal.ToString());
    }

    [Fact]
    public void The_waits_and_the_limits_are_the_ones_of_the_record()
    {
        var values = Good();
        var settings = Read(values);

        Assert.Equal(TimeSpan.FromSeconds(2), settings.ConfirmAfter);
        Assert.Equal(TimeSpan.FromSeconds(10), settings.Timeout);
        Assert.Equal(TimeSpan.FromSeconds(5), settings.FirstRetry);
        Assert.Equal(8, settings.Attempts);
        Assert.Equal("http://+:8080", settings.ChargesUrl);
        Assert.Equal("http://+:8081", settings.ControlsUrl);
        Assert.Equal(new Uri("http://receiver.test/payments"), settings.WebhookUrl);
        Assert.Equal("of the charges", settings.ChargesSecret);
        Assert.Equal("of the controls", settings.ControlsSecret);
        Assert.Equal(WebhookSignature.From(values["Webhook:Secret"]!)!.Sign("evt_1", 1, [1]), settings.Signature.Sign("evt_1", 1, [1]));
    }

    [Fact]
    public void A_wait_can_be_changed_by_its_setting()
    {
        var values = Good();
        values["Webhook:ConfirmAfterSeconds"] = "0";
        values["Webhook:TimeoutSeconds"] = "0.5";

        Assert.Equal(TimeSpan.Zero, Read(values).ConfirmAfter);
        Assert.Equal(TimeSpan.FromMilliseconds(500), Read(values).Timeout);
    }
}
