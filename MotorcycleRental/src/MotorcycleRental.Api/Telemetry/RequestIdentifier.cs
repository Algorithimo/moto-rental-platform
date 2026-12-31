using System.Diagnostics;

namespace MotorcycleRental.Api.Telemetry
{
    /// <summary>
    /// The one identifier of a request (D262): its trace id, which is in the header of the answer, in each line of the log,
    /// in a refusal and in the trace. The web server makes it, also with the telemetry turned off.
    /// </summary>
    public static class RequestIdentifier
    {
        public static string Of(HttpContext context) => Activity.Current?.TraceId.ToHexString() ?? context.TraceIdentifier;
    }
}
