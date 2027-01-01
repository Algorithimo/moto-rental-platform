using Microsoft.Extensions.Configuration;
using MotorcycleRental.Infrastructure.Telemetry;

namespace MotorcycleRental.UnitTests.Infrastructure;

public class TelemetrySettingTests
{
    private static Uri? Read(string? value) => TelemetrySetting.Read(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Telemetry:OtlpEndpoint"] = value }).Build());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void With_no_address_the_telemetry_is_off(string? value) => Assert.Null(Read(value));

    [Fact]
    public void The_address_comes_from_the_setting() => Assert.Equal(new Uri("http://telemetry:18890"), Read("http://telemetry:18890"));

    [Theory]
    [InlineData("telemetry:18890")]
    [InlineData("ftp://x")]
    [InlineData("/v1")]
    public void An_address_that_is_not_http_stops_the_start_and_names_the_setting(string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read(value));

        Assert.Contains("Telemetry:OtlpEndpoint", error.Message);
    }
}
