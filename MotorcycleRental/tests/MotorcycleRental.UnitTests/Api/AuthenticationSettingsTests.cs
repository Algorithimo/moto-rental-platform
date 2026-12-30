using Microsoft.Extensions.Configuration;
using MotorcycleRental.Api.Security;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>How the API learns which identity provider it believes (#28).</summary>
public class AuthenticationSettingsTests
{
    private const string Issuer = "https://id.example/realms/moto";

    private static AuthenticationSettings Read(params (string Key, string? Value)[] settings) =>
        AuthenticationSettings.Read(new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void The_issuer_is_required_and_the_message_names_the_setting(string? issuer)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read(("Authentication:Issuer", issuer)));

        Assert.Contains("Authentication:Issuer", error.Message);
    }

    [Fact]
    public void With_the_issuer_alone_the_rest_is_the_strict_choice()
    {
        var settings = Read(("Authentication:Issuer", Issuer));

        Assert.Equal(Issuer, settings.Issuer);
        Assert.Equal("https://id.example/realms/moto/.well-known/openid-configuration", settings.MetadataAddress);
        Assert.Equal("moto-rental-api", settings.Audience);
        Assert.Equal("roles", settings.RoleClaim);
        Assert.True(settings.RequireHttpsMetadata);
    }

    [Fact]
    public void Each_value_comes_from_its_setting()
    {
        var settings = Read(
            ("Authentication:Issuer", Issuer),
            ("Authentication:MetadataAddress", "http://inside:8080/document"),
            ("Authentication:Audience", "another-api"),
            ("Authentication:RoleClaim", "groups"),
            ("Authentication:RequireHttpsMetadata", "false"));

        Assert.Equal("http://inside:8080/document", settings.MetadataAddress);
        Assert.Equal("another-api", settings.Audience);
        Assert.Equal("groups", settings.RoleClaim);
        Assert.False(settings.RequireHttpsMetadata);
    }
}
