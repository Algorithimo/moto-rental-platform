using Microsoft.Extensions.Configuration;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Infrastructure.Payments;

namespace MotorcycleRental.UnitTests.Infrastructure;

public class PaymentSettingTests
{
    private static readonly string Secret = $"secret-{Guid.NewGuid():N}";

    private static PaymentSettings Read(params (string Key, string? Value)[] settings)
    {
        var values = new Dictionary<string, string?>();
        foreach (var (key, value) in settings) values[key] = value;
        return PaymentSetting.Read(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
    }

    [Fact]
    public void With_nothing_configured_there_is_no_provider_and_the_times_are_the_defaults()
    {
        var settings = Read();

        Assert.Null(settings.Url);
        Assert.Equal([1, 10, 5, 300, 3600], new[]
        {
            settings.PollingInterval, settings.AttemptTimeout, settings.FirstRetryDelay, settings.MaxRetryDelay, settings.AskAgainAfter
        }.Select(time => time.TotalSeconds));
        Assert.Equal(10, settings.BatchSize);
        Assert.Null(Read(("Payments:Provider", "none")).Url);
    }

    [Fact]
    public void The_provider_and_the_pace_come_from_the_settings()
    {
        var settings = Read(("Payments:Provider", "Http"), ("Payments:Url", "http://provider.test:8080"), ("Payments:Secret", Secret),
            ("Payments:PollingIntervalSeconds", "0.1"), ("Payments:AttemptTimeoutSeconds", "0.2"), ("Payments:FirstRetryDelaySeconds", "0.3"),
            ("Payments:MaxRetryDelaySeconds", "0.4"), ("Payments:AskAgainAfterSeconds", "0.5"), ("Payments:BatchSize", "7"));

        Assert.Equal((new Uri("http://provider.test:8080"), Secret, 7), (settings.Url, settings.Secret, settings.BatchSize));
        Assert.Equal([100, 200, 300, 400, 500], new[]
        {
            settings.PollingInterval, settings.AttemptTimeout, settings.FirstRetryDelay, settings.MaxRetryDelay, settings.AskAgainAfter
        }.Select(time => time.TotalMilliseconds));
    }

    [Theory]
    [InlineData("Payments:Provider", "Stripe")]
    [InlineData("Payments:Provider", "7")]
    [InlineData("Payments:Url", null)]
    [InlineData("Payments:Url", "/charges")]
    [InlineData("Payments:Url", "ftp://provider.test")]
    [InlineData("Payments:Secret", null)]
    [InlineData("Payments:Secret", "  ")]
    [InlineData("Payments:Secret", "two words")]
    [InlineData("Payments:Secret", "line\nbreak")]
    [InlineData("Payments:Secret", "sécret")]
    [InlineData("Payments:PollingIntervalSeconds", "0")]
    [InlineData("Payments:AttemptTimeoutSeconds", "0")]
    [InlineData("Payments:FirstRetryDelaySeconds", "-1")]
    [InlineData("Payments:MaxRetryDelaySeconds", "0")]
    [InlineData("Payments:AskAgainAfterSeconds", "0")]
    [InlineData("Payments:BatchSize", "0")]
    public void A_wrong_setting_stops_the_start_and_is_named_without_the_secret(string key, string? value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read(("Payments:Provider", "Http"),
            ("Payments:Url", "http://provider.test"), ("Payments:Secret", Secret), (key, value)));

        Assert.Contains(key, error.Message);
        Assert.DoesNotContain(Secret, error.Message);
        if (key == "Payments:Secret" && !string.IsNullOrWhiteSpace(value)) Assert.DoesNotContain(value, error.Message);
    }
}
