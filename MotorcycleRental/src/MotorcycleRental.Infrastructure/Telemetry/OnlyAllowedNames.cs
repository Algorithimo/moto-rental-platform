using System.Diagnostics;
using OpenTelemetry;

namespace MotorcycleRental.Infrastructure.Telemetry
{
    /// <summary>
    /// What leaves in a span, and in a metric, is this list (D261): a name that a new version of a library adds stays here
    /// until somebody reads it. The path, the query and the agent of a client may hold personal data;
    /// "db.npgsql.data_source" is the connection string without its password. It runs before the processor that exports.
    /// </summary>
    internal sealed class OnlyAllowedNames : BaseProcessor<Activity>
    {
        internal static readonly HashSet<string> Names =
        [
            "http.request.method", "http.route", "http.response.status_code", "url.scheme", "server.address", "server.port", "error.type",
            "db.system.name", "db.namespace", "db.operation.name", "db.collection.name", "db.stored_procedure.name",
            // the text of the command as the code writes it: the values go as parameters, which are in no attribute
            "db.query.text", "db.response.status_code",
            // of an event, from our settings. The conventions still mark these names as in development: they may change
            "messaging.system.name", "messaging.operation.type", "messaging.destination.name",
            // only in metrics
            "http.connection.state", "db.client.connection.state"
        ];

        // The message of an exception may quote what a person wrote, and the default is written only when the name is not
        // there. An event cannot be taken from a span that ended, so it is done when the exception is recorded. A source added
        // to the traces that records exceptions is named here too
        private readonly ActivityListener _exceptions = new()
        {
            ShouldListenTo = source => source.Name is "Npgsql" or "System.Net.Http",
            ExceptionRecorder = (Activity _, Exception _, ref TagList tags) =>
            {
                tags.Add("exception.message", "");
                tags.Add("exception.stacktrace", "");
            }
        };

        public OnlyAllowedNames() => ActivitySource.AddActivityListener(_exceptions);

        public override void OnEnd(Activity span)
        {
            // A request refused by the limit is not exported, as it is not in the log (#210); the metric counts it
            if (span.Kind == ActivityKind.Server && span.GetTagItem("http.response.status_code") is 429)
            {
                span.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;
                return;
            }

            // the description, where Npgsql writes the message of an exception of its own
            span.SetStatus(span.Status);

            foreach (var (name, _) in span.TagObjects.ToList())
            {
                if (!Names.Contains(name)) span.SetTag(name, null);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _exceptions.Dispose();
            base.Dispose(disposing);
        }
    }
}
