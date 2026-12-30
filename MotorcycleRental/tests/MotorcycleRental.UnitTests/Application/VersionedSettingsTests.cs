using Microsoft.Extensions.Configuration;
using MotorcycleRental.Api.Clock;
using MotorcycleRental.Api.Cors;
using MotorcycleRental.Api.Limits;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>The settings files travel with the repository and with the image, so they carry no credential and allow no browser origin.</summary>
public class VersionedSettingsTests
{
    [Theory]
    [InlineData("appsettings.json")]
    [InlineData("appsettings.Development.json")]
    public void A_versioned_settings_file_has_no_password_and_no_connection_string(string file)
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));

        Assert.DoesNotContain("Password", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ConnectionStrings", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UserName", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_versioned_settings_allow_no_origin()
    {
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();

        Assert.Empty(CorsSettings.AllowedOrigins(settings));
    }

    /// <summary>The issuer belongs to each environment: with none, the API does not start.</summary>
    [Fact]
    public void The_versioned_settings_name_what_is_read_in_a_token_and_no_issuer()
    {
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();

        Assert.Equal("moto-rental-api", settings["Authentication:Audience"]);
        Assert.Equal("roles", settings["Authentication:RoleClaim"]);
        Assert.Null(settings["Authentication:Issuer"]);
        Assert.Null(settings["Authentication:RequireHttpsMetadata"]);
    }

    [Fact]
    public void The_versioned_settings_state_the_limits()
    {
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();

        Assert.Equal("100", settings["RateLimit:PermitsPerMinute"]);
        Assert.Equal("65536", settings["RequestLimits:MaxJsonBodyBytes"]);
        Assert.Equal("5242880", settings["RequestLimits:MaxPhotoBytes"]);
        Assert.Equal("24", settings["Idempotency:KeyLifetimeHours"]);
        Assert.Equal("60", settings["Idempotency:ClaimSeconds"]);
        Assert.Equal("24", settings["Idempotency:RemoveAfterHours"]);
    }

    [Fact]
    public void The_versioned_settings_state_the_time_zone_of_the_business()
    {
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();

        Assert.Equal("America/Sao_Paulo", settings["Business:TimeZone"]);
        Assert.Equal("America/Sao_Paulo", BusinessTimeZoneSetting.Read(new ConfigurationBuilder().Build()).Id);
    }
}
