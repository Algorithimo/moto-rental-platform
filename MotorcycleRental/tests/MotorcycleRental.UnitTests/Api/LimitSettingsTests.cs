using Microsoft.Extensions.Configuration;
using MotorcycleRental.Api.Limits;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>How the limits of rate and size are read from the settings.</summary>
public class LimitSettingsTests
{
    private static LimitSettings Read(params (string Key, string? Value)[] settings) =>
        LimitSettings.Read(new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build());

    [Fact]
    public void No_setting_gives_the_limits_of_the_versioned_settings()
    {
        var limits = Read();

        Assert.Equal(100, limits.PermitsPerWindow);
        Assert.Equal(TimeSpan.FromMinutes(1), limits.Window);
        Assert.Equal(65536, limits.MaxJsonBodyBytes);
        Assert.Equal(5242880, limits.MaxPhotoBytes);
    }

    [Fact]
    public void Each_limit_comes_from_its_setting()
    {
        var limits = Read(
            ("RateLimit:PermitsPerMinute", "7"),
            ("RateLimit:WindowSeconds", "5"),
            ("RequestLimits:MaxJsonBodyBytes", "10"),
            ("RequestLimits:MaxPhotoBytes", "20"));

        Assert.Equal(7, limits.PermitsPerWindow);
        Assert.Equal(TimeSpan.FromSeconds(5), limits.Window);
        Assert.Equal(10, limits.MaxJsonBodyBytes);
        Assert.Equal(20, limits.MaxPhotoBytes);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void A_window_that_is_not_positive_is_one_minute(string seconds)
    {
        Assert.Equal(TimeSpan.FromMinutes(1), Read(("RateLimit:WindowSeconds", seconds)).Window);
    }
}
