using Serilog;
using Serilog.Configuration;

namespace MotorcycleRental.Api.Telemetry
{
    /// <summary>
    /// How each line of the log is written, in the console and in the file: the formats of the two sinks with the trace id
    /// before the message. No word goes around it, because a line outside a request has none.
    /// </summary>
    public static class LogLines
    {
        private const string Line = "{TraceId} {Message:lj}{NewLine}{Exception}";

#pragma warning disable CA1305 // a culture here would change the text of the log
        public static LoggerConfiguration ConsoleAndFile(this LoggerSinkConfiguration to, string file) => to
            .Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] " + Line)
            .WriteTo.File(file, outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] " + Line,
                rollingInterval: RollingInterval.Day, fileSizeLimitBytes: 10 * 1024 * 1024, rollOnFileSizeLimit: true, retainedFileCountLimit: 7);
#pragma warning restore CA1305
    }
}
