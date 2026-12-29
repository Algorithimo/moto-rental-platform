using Microsoft.Extensions.Configuration;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Infrastructure.Messaging;

namespace MotorcycleRental.UnitTests.Infrastructure;

public class OutboxSettingTests
{
    private static OutboxSettings Read(params (string Key, string Value)[] settings) =>
        OutboxSetting.Read(new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value)).Build());

    [Fact]
    public void With_no_setting_the_pace_is_the_default()
    {
        Assert.Equal(new OutboxSettings(), Read());
    }

    [Fact]
    public void The_pace_comes_from_the_settings()
    {
        var settings = Read(("Outbox:PollingIntervalSeconds", "0.5"), ("Outbox:BatchSize", "7"), ("Outbox:MaxRetryDelaySeconds", "9"),
            ("Outbox:RemoveSentAfterDays", "2"));

        Assert.Equal(new OutboxSettings { PollingInterval = TimeSpan.FromSeconds(0.5), BatchSize = 7, MaxRetryDelay = TimeSpan.FromSeconds(9), RemoveSentAfter = TimeSpan.FromDays(2) }, settings);
    }

    [Theory]
    [InlineData("Outbox:PollingIntervalSeconds", "0")]
    [InlineData("Outbox:BatchSize", "0")]
    [InlineData("Outbox:BatchSize", "-1")]
    [InlineData("Outbox:MaxRetryDelaySeconds", "0")]
    [InlineData("Outbox:RemoveSentAfterDays", "0")]
    [InlineData("Outbox:RemoveSentAfterDays", "-1")]
    public void A_pace_that_would_never_send_or_never_rest_stops_the_start_and_names_the_setting(string key, string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read((key, value)));

        Assert.Contains(key, error.Message);
    }
}
