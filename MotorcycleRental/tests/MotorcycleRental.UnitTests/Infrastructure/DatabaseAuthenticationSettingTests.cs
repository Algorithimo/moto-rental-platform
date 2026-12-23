using Microsoft.Extensions.Configuration;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>The setting that says how the application signs in to the database.</summary>
public class DatabaseAuthenticationSettingTests
{
    private static IConfiguration Settings(string? value) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Database:Authentication"] = value })
            .Build();

    [Fact]
    public void With_no_setting_the_database_is_signed_in_with_the_password()
    {
        Assert.Equal(DatabaseAuthentication.Password, DatabaseAuthenticationSetting.Read(new ConfigurationBuilder().Build()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Password")]
    public void An_empty_setting_or_Password_means_the_password(string value)
    {
        Assert.Equal(DatabaseAuthentication.Password, DatabaseAuthenticationSetting.Read(Settings(value)));
    }

    [Theory]
    [InlineData("ManagedIdentity")]
    [InlineData("managedidentity")]
    public void ManagedIdentity_is_read_in_any_letter_case(string value)
    {
        Assert.Equal(DatabaseAuthentication.ManagedIdentity, DatabaseAuthenticationSetting.Read(Settings(value)));
    }

    [Theory]
    [InlineData("Certificate")]
    [InlineData("7")]
    public void An_unknown_value_is_refused_naming_the_setting_and_the_accepted_values(string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => DatabaseAuthenticationSetting.Read(Settings(value)));

        Assert.Contains("Database:Authentication", error.Message);
        Assert.Contains($"'{value}'", error.Message);
        Assert.Contains("Password, ManagedIdentity", error.Message);
    }
}
