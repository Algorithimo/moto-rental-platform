namespace MotorcycleRental.UnitTests.Application;

/// <summary>The settings files travel with the repository and with the image, so they carry no credential.</summary>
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
}
