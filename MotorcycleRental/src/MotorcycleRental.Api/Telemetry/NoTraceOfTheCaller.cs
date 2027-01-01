using System.Diagnostics;

namespace MotorcycleRental.Api.Telemetry
{
    /// <summary>
    /// The web server reads the trace of a request with this, and it reads nothing: each request begins a trace of its own
    /// (D262). With the one of the client, two requests could have one identifier, or a request ask not to be recorded.
    /// </summary>
    public sealed class NoTraceOfTheCaller : DistributedContextPropagator
    {
        public override IReadOnlyCollection<string> Fields => [];

        public override void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter) { }

        public override void ExtractTraceIdAndState(object? carrier, PropagatorGetterCallback? getter, out string? traceId, out string? traceState) =>
            traceId = traceState = null;

        public override IEnumerable<KeyValuePair<string, string?>>? ExtractBaggage(object? carrier, PropagatorGetterCallback? getter) => null;
    }
}
