using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using MotorcycleRental.PaymentSimulator;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.PaymentSimulator;

public class SimulatorAnswerTests
{
    [Fact]
    public async Task An_error_nobody_expected_also_says_it_is_simulated()
    {
        var http = new DefaultHttpContext();
        http.Request.Headers.Authorization = "Bearer the secret";
        http.Response.Body = new MemoryStream();
        var log = new RecordingLogger<Simulator>();

        await Simulator.AnswerAsync(http, "the secret", _ => throw new InvalidOperationException("broken, on purpose"), log);

        Assert.Equal(500, http.Response.StatusCode);
        http.Response.Body.Position = 0;
        var body = (await JsonDocument.ParseAsync(http.Response.Body, cancellationToken: TestContext.Current.CancellationToken)).RootElement;
        Assert.True(body.GetProperty("simulated").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("error").GetString()));
        Assert.DoesNotContain("on purpose", body.GetRawText());
        Assert.Equal("broken, on purpose", Assert.Single(log.Entries, e => e.Level == LogLevel.Error).Exception!.Message);
    }
}
