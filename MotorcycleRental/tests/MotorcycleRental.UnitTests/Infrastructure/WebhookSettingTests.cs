using Microsoft.Extensions.Configuration;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Infrastructure.Payments;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>With which secret and which tolerance the events are checked, and what stops the start (S24 and S25 of the plan of #68).</summary>
public class WebhookSettingTests
{
    private static string SecretOf(int bytes) => "whsec_" + Convert.ToBase64String(new byte[bytes]);

    private static WebhookSettings? Read(string? secret, string? tolerance = null) => WebhookSetting.Read(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Payments:Webhook:Secret"] = secret, ["Payments:Webhook:ToleranceSeconds"] = tolerance })
        .Build());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void With_no_secret_there_is_no_receiver(string? secret)
    {
        Assert.Null(Read(secret));
    }

    [Theory]
    [InlineData(24)]
    [InlineData(64)]
    public void The_key_is_the_bytes_after_the_prefix_and_the_tolerance_is_five_minutes(int bytes)
    {
        var settings = Read(SecretOf(bytes))!;

        Assert.Equal(new byte[bytes], settings.Key);
        Assert.Equal(300, settings.ToleranceSeconds);
    }

    [Fact]
    public void A_wrong_secret_stops_the_start_and_is_not_told()
    {
        foreach (var secret in new[] { SecretOf(23), SecretOf(65), SecretOf(32)[6..], "WHSEC_" + SecretOf(32)[6..], "whsec_", "whsec_not base64!" })
        {
            var error = Assert.Throws<InvalidOperationException>(() => Read(secret));

            Assert.Contains("Payments:Webhook:Secret", error.Message);
            if (secret != "whsec_") Assert.DoesNotContain(secret, error.Message);
        }
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("3600", 3600)]
    public void The_tolerance_comes_from_the_setting(string value, int expected)
    {
        Assert.Equal(expected, Read(SecretOf(32), value)!.ToleranceSeconds);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("3601")]
    [InlineData("0.5")]
    [InlineData("five")]
    [InlineData("99999999999")]
    public void A_tolerance_that_would_turn_the_check_off_stops_the_start(string value)
    {
        foreach (var secret in new[] { SecretOf(32), null })
        {
            var error = Assert.Throws<InvalidOperationException>(() => Read(secret, value));

            Assert.Contains("Payments:Webhook:ToleranceSeconds", error.Message);
        }
    }
}
