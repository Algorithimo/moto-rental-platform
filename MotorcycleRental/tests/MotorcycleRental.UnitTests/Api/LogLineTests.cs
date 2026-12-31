using System.Diagnostics;
using MotorcycleRental.Api.Telemetry;
using Serilog;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>The lines as the real sinks of the API write them: each has a formatter of its own.</summary>
public class LogLineTests
{
    [Fact]
    public void A_line_inside_a_request_has_its_trace_id_and_one_outside_has_none()
    {
        var folder = Directory.CreateTempSubdirectory();
        var realConsole = Console.Out;
        var console = new StringWriter();
        string id;
        try
        {
            Console.SetOut(TextWriter.Synchronized(console));
            using var log = new LoggerConfiguration().WriteTo.ConsoleAndFile(Path.Combine(folder.FullName, "log-.txt")).CreateLogger();
            using (var request = new Activity("request").Start())
            {
                id = request.TraceId.ToHexString();
                log.Information("written inside");
            }

            Activity.Current = null;
            log.Information("written outside");
        }
        finally
        {
            Console.SetOut(realConsole);
        }

        var file = File.ReadAllText(Assert.Single(folder.GetFiles()).FullName);
        folder.Delete(recursive: true);
        Assert.All([console.ToString(), file], written =>
        {
            var lines = written.Split('\n', StringSplitOptions.TrimEntries);
            Assert.EndsWith($" {id} written inside", Assert.Single(lines, line => line.Contains("written inside")));
            Assert.Matches(@"\] +written outside$", Assert.Single(lines, line => line.Contains("written outside")));
        });
    }
}
