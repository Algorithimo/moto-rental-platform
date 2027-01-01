using System.Diagnostics;
using OpenTelemetry.Trace;

namespace MotorcycleRental.Infrastructure.Telemetry
{
    /// <summary>
    /// What begins a trace: a request received and an HTTP call. A command of the database with nothing behind it does not,
    /// because the worker looks at the outbox each second. What has a parent does as the parent.
    /// </summary>
    public static class TraceStart
    {
        /// <summary>A new one for each provider, which disposes it at its end.</summary>
        public static Sampler NewSampler() => new ParentBasedSampler(new WithNoParent());

        private sealed class WithNoParent : Sampler
        {
            // a sampler is told the name and the kind of a span, and not its source
            public override SamplingResult ShouldSample(in SamplingParameters span) =>
                new(span.Kind == ActivityKind.Server || span.Name == "System.Net.Http.HttpRequestOut");
        }
    }
}
