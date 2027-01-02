using Microsoft.Extensions.Configuration;
using MotorcycleRental.Application.LiveUpdates;
using MotorcycleRental.Infrastructure.LiveUpdates;

namespace MotorcycleRental.UnitTests.Infrastructure;

public class LiveUpdatesSettingTests
{
    private static LiveUpdatesSettings Read(params (string Key, string? Value)[] settings) =>
        LiveUpdatesSetting.Read(new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => s.Value)).Build());

    private static double[] Seconds(LiveUpdatesSettings settings) =>
        [settings.PollingInterval.TotalSeconds, settings.RoundTimeout.TotalSeconds, settings.LookBack.TotalSeconds, settings.RemoveAfter.TotalSeconds];

    [Fact]
    public void With_nothing_configured_it_is_on_with_the_times_of_the_plan()
    {
        var settings = Read();

        Assert.True(settings.Enabled);
        Assert.Equal([1, 5, 60, 3600], Seconds(settings));
    }

    [Fact]
    public void The_pace_comes_from_the_settings()
    {
        var settings = Read(("LiveUpdates:Enabled", "false"), ("LiveUpdates:PollingIntervalSeconds", "0.1"), ("LiveUpdates:RoundTimeoutSeconds", "2"),
            ("LiveUpdates:LookBackSeconds", "3"), ("LiveUpdates:RemoveAfterMinutes", "0.1"));

        Assert.False(settings.Enabled);
        Assert.Equal([0.1, 2, 3, 6], Seconds(settings));
    }

    /// <summary>The last one: a change removed while it can still be read would never be told.</summary>
    [Theory]
    [InlineData("LiveUpdates:Enabled", "yes")]
    [InlineData("LiveUpdates:PollingIntervalSeconds", "0")]
    [InlineData("LiveUpdates:RoundTimeoutSeconds", "-1")]
    [InlineData("LiveUpdates:LookBackSeconds", "0")]
    [InlineData("LiveUpdates:RemoveAfterMinutes", "0")]
    [InlineData("LiveUpdates:RemoveAfterMinutes", "1")]
    public void A_wrong_setting_stops_the_start_and_is_named(string key, string value) =>
        Assert.Contains(key, Assert.Throws<InvalidOperationException>(() => Read((key, value))).Message);
}
