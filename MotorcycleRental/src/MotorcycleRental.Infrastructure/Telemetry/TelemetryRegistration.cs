using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Infrastructure.Payments;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace MotorcycleRental.Infrastructure.Telemetry
{
    public static class TelemetryRegistration
    {
        /// <summary>An attempt to send is given up after this: a receiver that does not answer holds the end of the process.</summary>
        private const int AttemptTimeoutMilliseconds = 2000;

        private const string RuntimeMeter = "System.Runtime";

        /// <summary>
        /// Records the traces and the metrics of a process and sends them to the address of the setting, in batches, from a thread of their
        /// own, where a failure stays (D260). With no address nothing is registered. What only one process has comes in
        /// <paramref name="moreTraces"/>.
        /// </summary>
        public static IServiceCollection AddTelemetry(
            this IServiceCollection services,
            IConfiguration configuration,
            string serviceName,
            Action<TracerProviderBuilder>? moreTraces = null)
        {
            if (TelemetrySetting.Read(configuration) is not { } address) return services;

            // One for the process. With any other the instrumentation of the web server reads the header of the trace again, and
            // a request would continue the trace of its client (D262)
            Sdk.SetDefaultTextMapPropagator(new TraceContextPropagator());

            services.AddOpenTelemetry()
                .ConfigureResource(resource => resource.AddService(serviceName))
                .WithTracing(traces =>
                {
                    traces.SetSampler(TraceStart.NewSampler());
                    // .NET and Npgsql write the first two by themselves: no package of instrumentation is needed
                    traces.AddSource("System.Net.Http", "Npgsql", EventTrace.SourceName, ChargeRequesterService.SourceName);
                    moreTraces?.Invoke(traces);
                    traces.AddProcessor(new OnlyAllowedNames());
                    traces.AddOtlpExporter(options => SendTo(options, address, "v1/traces"));
                })
                .WithMetrics(metrics => metrics
                    .AddMeter("Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel", "System.Net.Http", "Npgsql", RuntimeMeter)
                    // the name of the pool of Npgsql is the connection string without its password. The runtime writes no text of ours
                    .AddView(instrument => instrument.Meter.Name == RuntimeMeter ? null : new MetricStreamConfiguration { TagKeys = [.. OnlyAllowedNames.Names] })
                    .AddOtlpExporter(options => SendTo(options, address, "v1/metrics")));

            return services;
        }

        private static void SendTo(OtlpExporterOptions options, Uri address, string signal)
        {
            options.Protocol = OtlpExportProtocol.HttpProtobuf;
            // the library adds the path of the signal only to an address that comes from its own variables
            options.Endpoint = new Uri($"{address.AbsoluteUri.TrimEnd('/')}/{signal}");
            options.TimeoutMilliseconds = AttemptTimeoutMilliseconds;
        }
    }
}
