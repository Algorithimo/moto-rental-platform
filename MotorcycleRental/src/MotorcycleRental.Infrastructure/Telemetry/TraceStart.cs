using System.Diagnostics;
using MotorcycleRental.Infrastructure.Payments;
using OpenTelemetry.Trace;

namespace MotorcycleRental.Infrastructure.Telemetry
{
    /// <summary>
    /// What begins a trace: a request received, an HTTP call, an event sent or received with no trace of its own, and a
    /// request for a charge. A command of
    /// the database with nothing behind it does not, because the worker looks at the outbox each second. What has a parent does
    /// as the parent.
    /// </summary>
    public static class TraceStart
    {
        /// <summary>A new one for each provider, which disposes it at its end.</summary>
        public static Sampler NewSampler() => new ParentBasedSampler(new WithNoParent());

        private sealed class WithNoParent : Sampler
        {
            // a sampler is told the name and the kind of a span, and not its source
            public override SamplingResult ShouldSample(in SamplingParameters span) =>
                new(span.Kind is ActivityKind.Server or ActivityKind.Producer or ActivityKind.Consumer
                    || span.Name is "System.Net.Http.HttpRequestOut" or ChargeRequesterService.SpanName);
        }
    }
}
