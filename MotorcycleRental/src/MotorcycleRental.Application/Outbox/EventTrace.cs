using System.Diagnostics;

namespace MotorcycleRental.Application.Outbox
{
    /// <summary>
    /// Carries the trace of a request with its event, through the outbox and the broker (#42). A name given here is written by
    /// the code and never read from a message: the list of what may leave (D261) looks at the attributes and not at the names.
    /// </summary>
    public static class EventTrace
    {
        /// <summary>Who records the traces listens to this name.</summary>
        public const string SourceName = "MotorcycleRental.Events";

        /// <summary>The header of a message that holds the trace, by the name that W3C gives it.</summary>
        public const string Header = "traceparent";

        private static readonly ActivitySource Source = new(SourceName);

        /// <summary>The trace of this moment as the <c>traceparent</c> of W3C; null when there is none.</summary>
        public static string? Current => Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity ? activity.Id : null;

        /// <summary>
        /// Opens a span in the trace of the text, or in one of its own when the text is no trace. Null when nobody records.
        /// </summary>
        public static Activity? Start(string name, ActivityKind kind, string? traceParent)
        {
            // Remote, or a trace that is not recorded would leave no span, and the next process would begin another
            ActivityContext.TryParse(traceParent, traceState: null, isRemote: true, out var parent);
            return Source.StartActivity(name, kind, parent);
        }

        /// <summary>Tells the type of the error and not its message, which may quote what a person wrote.</summary>
        public static void MarkAsFailed(this Activity? span, Exception error) =>
            span?.SetStatus(ActivityStatusCode.Error).SetTag("error.type", error.GetType().FullName);
    }
}
