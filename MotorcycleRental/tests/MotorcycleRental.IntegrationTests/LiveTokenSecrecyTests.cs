using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using MotorcycleRental.IntegrationTests.Support;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The token of the live channel is in the address, which a log and a trace like to write (#69, D306).</summary>
[Collection(ApiCollection.Name)]
public class LiveTokenSecrecyTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>The levels are the ones of the versioned settings of each environment, the framework included.</summary>
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task It_is_in_no_line_of_the_log_and_in_nothing_sent_to_the_telemetry(string environment)
    {
        var written = new Written();
        await using var receiver = await Receiver.StartAsync();
        var spans = new KeptSpans();
        string good = api.Issuer.Token(["driver"]), ended = api.Issuer.Token(["driver"], t => t.Expires = DateTime.UtcNow.AddHours(-1));
        const string broken = "what-was-sent-as-a-token";

        await using (var host = api.NewHost(b => b
            .UseEnvironment(environment)
            .UseSetting("Authentication:MetadataAddress", $"{TestIssuer.Issuer}/.well-known/openid-configuration") // Development names the local one
            .UseSetting("LiveUpdates:PollingIntervalSeconds", "0.1")
            .SendsTelemetryTo(receiver.Url, spans)
            .ConfigureTestServices(services => services.RemoveAll<ILoggerFactory>().AddSingleton<ILoggerFactory>(provider => new SerilogLoggerFactory(
                new LoggerConfiguration().ReadFrom.Configuration(provider.GetRequiredService<IConfiguration>()).WriteTo.Sink(written).CreateLogger(), dispose: true))))
            .OnTheWebServer())
        {
            await using (var screen = await LiveScreen.OpenAsync(host, LiveScreen.Driver, good))
            {
                await api.OnDatabaseAsync(db => { db.LiveChanges.Add(new(Domain.Enums.LiveChangeKind.Availability, Guid.NewGuid(), available: true)); return db.SaveChangesAsync(); });
                await Eventually.TrueAsync(() => Task.FromResult(screen.Told.Count > 0), "something is told");
            }

            using var client = host.CreateClient().SignIn(null);
            foreach (var address in new[] { $"{LiveScreen.Administrator}?access_token={good}", $"{LiveScreen.Driver}?access_token={ended}",
                $"{LiveScreen.Driver}?access_token={broken}", $"{LiveScreen.Driver}?access_token={good}", $"/api/drivers/me?access_token={good}" })
            {
                await client.ReadAsync(address);
            }

            await Eventually.TrueAsync(() => Task.FromResult(written.Lines.Count(l => l.Contains("Request completed", StringComparison.Ordinal)) >= 6), "the six requests in the log");
            await Eventually.TrueAsync(() => Task.FromResult(receiver.Count(LiveScreen.Driver[1..]) > 0), "the channel at the receiver");
        }

        // the signature is the secret part, and the last to be cut
        foreach (var token in new[] { good.Split('.')[2], ended.Split('.')[2], broken, "access_token" })
        {
            Assert.DoesNotContain(written.Lines, line => line.Contains(token, StringComparison.Ordinal));
            Assert.False(receiver.Has(token), "a token left in the telemetry");
        }

        var opened = Assert.Single(written.Lines, line => line.Contains("Status: 101", StringComparison.Ordinal));
        Assert.Contains($"GET {LiveScreen.Driver} -", opened);
        // one span for the connection: nothing for each message, and nothing for the rounds, which have no request behind them
        Assert.Equal(LiveScreen.Driver[1..], Assert.Single(spans.All, s => s.Kind == ActivityKind.Server && s.GetTagItem("http.response.status_code") is 101).GetTagItem("http.route")?.ToString()?.TrimStart('/'));
        Assert.DoesNotContain(spans.All, s => s.Source.Name.Contains("SignalR", StringComparison.Ordinal));
        Assert.DoesNotContain(spans.All, s => s.GetTagItem("db.query.text") is string sql && sql.Contains("LiveChanges", StringComparison.Ordinal));
    }

    private sealed class Written : ILogEventSink
    {
        private readonly ConcurrentQueue<string> _lines = [];

        public IReadOnlyList<string> Lines => [.. _lines];

        // the properties too: what the text does not show may be written by another format
        public void Emit(LogEvent logEvent) =>
            _lines.Enqueue($"{logEvent.RenderMessage(null).Replace("\"", "", StringComparison.Ordinal)} {string.Join(' ', logEvent.Properties)} {logEvent.Exception}");
    }
}
