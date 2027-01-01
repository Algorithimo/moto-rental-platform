using System.Diagnostics;

namespace MotorcycleRental.Application.Outbox
{
    /// <summary>Carries the trace of a request with its event, through the outbox and the broker (#42).</summary>
    public static class EventTrace
    {
        /// <summary>The trace of this moment as the <c>traceparent</c> of W3C; null when there is none.</summary>
        public static string? Current => Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity ? activity.Id : null;
    }
}
