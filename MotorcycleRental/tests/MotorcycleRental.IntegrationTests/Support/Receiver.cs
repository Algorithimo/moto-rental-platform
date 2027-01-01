using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// Takes the place of the dashboard and keeps every body it is sent, as bytes: what is not in them did not leave the
/// process, whatever library wrote it and in whatever field. A test changes how it answers.
/// </summary>
public sealed class Receiver : IAsyncDisposable
{
    public const string Traces = "/v1/traces";
    public const string Metrics = "/v1/metrics";

    // one character for each byte, so a text and an identifier are looked for in the same way
    private readonly ConcurrentQueue<(string Path, string Body)> _received = [];
    private WebApplication _server = null!;

    /// <summary>What happens after a body was kept.</summary>
    public RequestDelegate Answer { get; set; } = _ => Task.CompletedTask;

    public Uri Url { get; private set; } = null!;

    /// <summary>A port of 0 is a free one; another is the one that a receiver had before.</summary>
    public static async Task<Receiver> StartAsync(int port = 0)
    {
        var receiver = new Receiver();
        receiver._server = await RealWebServer.StartAsync(receiver.KeepAsync, port);
        receiver.Url = new Uri(receiver._server.Urls.Single());
        return receiver;
    }

    private async Task KeepAsync(HttpContext http)
    {
        using var body = new MemoryStream();
        await http.Request.Body.CopyToAsync(body);
        _received.Enqueue((http.Request.Path, Encoding.Latin1.GetString(body.ToArray())));
        await Answer(http);
    }

    private int _givenUp;

    /// <summary>How many calls were given up by who made them, while the receiver is silent.</summary>
    public int GivenUp => _givenUp;

    /// <summary>From now on it takes a call and never answers.</summary>
    public void BeSilent() => Answer = async http =>
    {
        await Task.Delay(Timeout.Infinite, http.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default);
        Interlocked.Increment(ref _givenUp);
    };

    /// <summary>How many times a text is in what came to this address, or to both.</summary>
    public int Count(string text, string? path = null) => CountBytes(Encoding.UTF8.GetBytes(text), path);

    public bool Has(string text, string? path = null) => Count(text, path) > 0;

    /// <summary>How many spans of this trace came. The format has the identifier as 16 bytes.</summary>
    public int Spans(string traceId) => CountBytes(Convert.FromHexString(traceId), Traces);

    private int CountBytes(byte[] bytes, string? path)
    {
        var text = Encoding.Latin1.GetString(bytes);
        return _received.Where(r => path is null || r.Path == path).Sum(r => r.Body.Split(text, StringSplitOptions.None).Length - 1);
    }

    public ValueTask DisposeAsync() => _server.DisposeAsync();
}

/// <summary>The spans of a process as the exporter gets them, for a test about the shape of a trace. It listens to every host of the process.</summary>
public sealed class KeptSpans : BaseProcessor<Activity>
{
    private readonly ConcurrentQueue<Activity> _spans = [];

    public IReadOnlyList<Activity> All => [.. _spans];

    public IReadOnlyList<Activity> Of(string traceId) => [.. _spans.Where(s => s.TraceId.ToHexString() == traceId)];

    public override void OnEnd(Activity data)
    {
        if (data.Recorded) _spans.Enqueue(data);
    }
}

public static class TelemetryOfAHost
{
    /// <summary>Turns the telemetry of a host on, at a pace for tests.</summary>
    public static IWebHostBuilder SendsTelemetryTo(this IWebHostBuilder builder, Uri address, KeptSpans? spans = null)
    {
        builder.UseSetting("Telemetry:OtlpEndpoint", address.ToString());
        builder.UseSetting("OTEL_BSP_SCHEDULE_DELAY", "100");
        return spans is null ? builder : builder.ConfigureTestServices(services =>
            services.ConfigureOpenTelemetryTracerProvider(traces => traces.AddProcessor(spans)));
    }
}
