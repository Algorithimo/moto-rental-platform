using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A test that names its port fails when another program holds it (#262). Read from the sources; a port kept in a
/// variable is not followed. The port inside a container is free to have a number when the one of the machine is random. No
/// collection: it needs no container.
/// </summary>
public class FixedPortTests
{
    private const string Helper = "Support/RealWebServer.cs";

    private static readonly Regex Listens = new(@"UseKestrel\(|UseUrls\(|ListenLocalhost\(|ListenAnyIP\(|\.Listen\(|WithPortBinding\((?!\d+, assignRandomHostPort: true\))|[""]urls[""]");
    private static readonly Regex FixedAddress = new(@"IPAddress\.\w+\s*,\s*[1-9]");

    [Fact]
    public void No_test_listens_on_a_fixed_port_or_starts_the_web_server_by_itself()
    {
        var root = Path.GetDirectoryName(ThisFile())!;
        var found = (
            from path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            let file = Path.GetRelativePath(root, path).Replace('\\', '/')
            where !file.StartsWith("bin/", StringComparison.Ordinal) && !file.StartsWith("obj/", StringComparison.Ordinal)
            from line in File.ReadLines(path).Select((text, index) => (Text: text, Number: index + 1))
            where Listens.IsMatch(line.Text) || FixedAddress.IsMatch(line.Text)
            select (File: file, line.Number, line.Text)).ToList();

        // a reading that finds no file is not a pass
        Assert.Contains(found, f => f.File == Helper);
        var refused = found.Where(f => f.File != Helper || FixedAddress.IsMatch(f.Text)).Select(f => $"{f.File}:{f.Number}");
        Assert.True(!refused.Any(), "Run a test on the real web server with OnTheWebServer(), and give no port by number: "
            + string.Join(", ", refused));
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;
}
