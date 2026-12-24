using Microsoft.Extensions.Configuration;
using MotorcycleRental.Api.Cors;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>How the list of origins allowed by CORS is read from the settings.</summary>
public class CorsSettingsTests
{
    private static string[] Read(params (string Key, string? Value)[] settings) =>
        CorsSettings.AllowedOrigins(new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build());

    [Fact]
    public void No_setting_allows_no_origin()
    {
        Assert.Empty(Read());
    }

    [Fact]
    public void Blank_origins_in_the_setting_are_ignored()
    {
        var origins = Read(
            ("Cors:AllowedOrigins:0", "https://app.example"),
            ("Cors:AllowedOrigins:1", " "),
            ("Cors:AllowedOrigins:2", ""));

        Assert.Equal(["https://app.example"], origins);
    }
}
