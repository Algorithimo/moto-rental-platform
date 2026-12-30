using Microsoft.Extensions.Configuration;
using MotorcycleRental.Infrastructure.Storage;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>The setting that says where the files are stored (#24).</summary>
public class StorageProviderSettingTests
{
    private static StorageProvider Read(string? provider, string? connectionString = null) =>
        StorageProviderSetting.Read(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:Provider"] = provider, ["Storage:ConnectionString"] = connectionString })
            .Build());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Folder")]
    [InlineData("folder")]
    public void No_setting_an_empty_one_or_Folder_means_the_folder(string? value) =>
        Assert.Equal(StorageProvider.Folder, Read(value));

    [Theory]
    [InlineData("AzureBlob")]
    [InlineData("azureblob")]
    public void AzureBlob_is_read_in_any_letter_case(string value) =>
        Assert.Equal(StorageProvider.AzureBlob, Read(value, "UseDevelopmentStorage=true"));

    [Theory]
    [InlineData("S3")]
    [InlineData("7")]
    public void An_unknown_value_is_refused_naming_the_setting_and_the_accepted_values(string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read(value, "a connection string"));

        Assert.Equal($"The setting Storage:Provider is '{value}'. Accepted values: Folder, AzureBlob.", error.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void AzureBlob_with_no_connection_string_is_refused_naming_the_setting(string? connectionString)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read("AzureBlob", connectionString));

        Assert.Contains("Storage:ConnectionString", error.Message);
    }
}
